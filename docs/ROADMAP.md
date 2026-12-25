# Roda roadmap: the daily-driver (desktop) build

What is decided for Roda as an everyday Windows 11 shell, beyond what is built. RodaPE (the Ianitor rescue build) is planned in the Ianitor handover, not here. Card numbers are the owner's decisions; the letter after a number is the option he picked. Nothing below is scheduled until he says so.

Started 3 Dec 2026. Sources: the daily-driver gap review (cards 482-500, 2 Dec), the file-search decision (item 4c, cards 821-833) the Muelle ideas (cards 930-935, 3 Dec) the shell survey (cards 866-910, 4 Dec) PowerToys (cards 911-918, 4 Dec) the screen grabber (919-925, 4 Dec) and the GitHub sweep (1300-1309, 4 Dec).

Decided but not built is open work. The table "Decided, not built" just below lists every such card, grouped by section, and is kept current; a review lists it as open work.

## Next milestones

The owner, 11 Dec 2026: "Microg and screen mirroring sounds like a nice pair of the next milestones". Both serve the rule
"Android as on the phone" (`docs/design.md`, section 1; the gaps in 3ad, "As on the phone"). The steps below are a
plan, not cards; what Roda looks like or asks is decided on a page first (questions 2740-2749 and 2760-2769, claimed
in the handover; Milestone B moved from 2750-2759, which the Code room's dispatcher had already used).

### Milestone A: your phone in Roda (screen mirroring)

The person's own phone, shown and used on the PC through scrcpy (Apache-2.0): its apps, store, sign-ins and
notifications as they are. Bank and ID apps run on the phone, but many hide their screen from mirroring, so the PC
shows black, and some refuse to start while developer options are on (correction, 11 Dec 2026). Section 4, "Your phone's apps in Roda"; code notes in
`INSPIRATION-VALUE.md`, "Useful code for Android".

| Step | What | Where | Notes |
|---|---|---|---|
| A1 | adb in Roda: find phones over USB and the network | Roda (C#) | **Code built 11 Dec 2026** (`src/Roda.Machines/Phone.cs`): Roda runs the adb.exe that comes with scrcpy and reads what it prints (`devices -l`, `mdns services`, `pair`, `connect`), and reads the phone's own name; QR pairing as Android expects it (2743A). No library: AdvancedSharpAdbClient (row 67) is left for installing apps later. Roda ships no adb; it comes in scrcpy's release (Google's platform tools). Not yet used by any screen; not tried on a phone |
| A2 | scrcpy as a part, as QEMU and Aesop Fenestra are: a row on the Spokes page, fetched on a yes (411), updated with the one "Check for updates" | Roda | **Built 11 Dec 2026**: part "scrcpy" in `spokes.json`, from scrcpy's own releases (Genymobile/scrcpy, Apache-2.0; each carries SHA256SUMS.txt, so Roda's checks apply unchanged), into C:\Roda\scrcpy. Starting scrcpy for the whole phone or one app (2742A), sound on the PC (2746A): `Scrcpy`, `ScrcpyCommand`. Not tried on a PC |
| A3 | Pairing without a manual (MSJW): Roda shows the steps with pictures, turning on wireless debugging and pairing by QR code where the phone offers it, once; then it knows the phone | Roda | The novice step of this milestone. QR code (2743A); a phone on a cable is offered once (2744A). **Built 11 Dec 2026** in the Phone room: three numbered steps (Developer options, Wireless debugging, scan) and the QR code beside them (QRCoder, MIT; checked to decode to the pairing text with an independent reader). Words only for now, no pictures of a phone's settings. **Cable offer (2744A) built 11 Dec 2026**: Windows' own USB notice (no timer) makes Roda ask adb a few times over a minute; a new phone on a cable, ready, brings "Use Pixel 8 in Roda?" in the status panel with Yes (the Phone room opens on it) and Not now (remembered for that phone, the newest 20 kept). Once per plug-in; the offer goes when the phone is taken out. Needs the scrcpy part (adb) and USB debugging already on; a phone without them is not seen. Not tried on a phone |
| A4 | The phone's apps as programs: listed with their names and icons, each opened in a window of its own (scrcpy's single-app display, to check) | Roda | In the Phone room (2740A), as "Screen · Apps" (2742A); the Programs menu's Android stop waits on 2731. **Built 11 Dec 2026**: the Apps view lists the apps scrcpy finds (those with an icon in the phone's app drawer), A to Z with lettered circles (no icons yet); a click opens one in a window of its own (Android 10 or newer; older phones show the whole phone). Not tried on a phone |
| A5 | When the phone leaves: locked, out of range, battery low; Roda says so plainly and reconnects by itself | Roda | MSJW; 2745A. Sound on the PC: 2746A. **Built 11 Dec 2026**: while the phone is away its picture stays, dimmed, with "Lost contact with the phone. Roda reconnects by itself when it is back."; Roda looks every 5 s while the room is on screen and every 30 s while a phone is in use or away, and connects again to a paired phone that announces itself on the network. It does not yet tell locked from out of range or low battery |
| A6 | Later: Roda's own client in C#, the phone's video in a Roda window, sharing work with Roda's planned VNC window | Roda | After A1-A5 work with scrcpy's own window |
| A7 | **Candidate, not decided (17 Dec 2026): iPhone and iPad in the Phone room through Mirract** (github.com/RayrenSX/iPhoneMirror, C#, GPL-3.0-only, v1.8.5, Windows x64) | Spoke (own exe) | Mirrors over USB or AirPlay with system audio; touch/keyboard control, recording, OBS output, local HTTP API and MCP. GPL, so a Spoke with its own exe and LICENSE, never code in Roda; Roda must work without it. Differs from Android: no per-app windows seen in its README (A4 has no iOS equivalent); installs Apple USB drivers through its own driver manager (heavier than adb); touch control needs iOS 17.4+, Developer Mode and a developer disk image; its README says iOS updates can break USB/AirPlay. Not built, run or code-read by us; quality, and whether its bundled UxPlay is GPL, unchecked. |

**Answered 11 Dec 2026** (page https://claude.ai/artifact/X6nFv8HoNtyFcrPuF4vhbU; the owner: "Roda phone: 2740: a phone room
· 2741: three buttons under the screen · 2742: both · 2743: qr code · 2744: roda offers, once · 2745: keep it, reconnect
by itself · 2746: on the pc"):

| Card | Decided |
|---|---|
| 2740A | **A Phone room**: a Phone tab in the left bar beside Programs and Android. The phone docks there as an Android app does (2664C), the bar widening to 440 DIP; "Open in its own window" on the right-click menu |
| 2741A | **Three buttons under the screen**: Android's back, home and recent apps, drawn as Roda's raised buttons under the phone's screen |
| 2742A | **Both**: the room shows the whole phone first, with a switch "Screen · Apps"; in Apps, Roda lists the phone's apps in a grid, each opening in a window of its own beside PC programs (Android 10 or newer) |
| 2743A | **QR code**: Roda shows a QR code that the phone scans from its Wireless debugging settings; the steps with pictures before it, once (A3). Android 11 or newer, same network |
| 2744A | **Roda offers, once**: a phone plugged in by cable brings a notice, "Use Pixel 8 in Roda?", Yes and Not now; Not now is remembered for that phone |
| 2745A | **Keep it, reconnect by itself**: the picture stays, dimmed, with one plain line (locked, out of range or low on battery); Roda reconnects by itself when the phone is back |
| 2746A | **On the PC**: while the phone is open in Roda its sound plays on the PC and shows as one line in the volume popup (Android 11 or newer) |

**User phone backups in the Phone room — answered 20 Dec 2026** (spun off from Effigi: everyday user backups, not forensic imaging; page `phone-backup-decisions.html`, outside the repo; the owner: `3870A 3871A 3872A 3873A 3874A 3875A 3876A 3877A`, every recommendation):

| Card | Decided |
|---|---|
| 3870A | **Third stop on the switch**: `Screen · Apps · Backup` in the Phone room header, widening the panel to 440 DIP like `Apps`; "Open folder" opens the backup folder in Dossier or Explorer (`FileManagerChoice`) |
| 3871A | **Manual + one-time plug-in offer**: always runnable with "Back up now"; when a phone is plugged in by USB (`UsbWatch`, 2744A) and has no backup or one older than 7 days, post one calm status-panel offer ("Back up Pixel 8 now?", Back up / Not now) |
| 3872A | **Default backup folder**: `C:\Roda\Backups\Phones\<phone>` (following `RodaDrive.Root`, 2770A; private ACL via `RodaDrive.EnsurePrivateFolder`, this account/SYSTEM/Administrators only); any folder or external drive can be chosen via "Folder..." |
| 3873A | **Everything readable by default**: Photos & videos (`DCIM`, `Pictures`, `Movies`), Downloads & documents (`Download`, `Documents`), Contacts (`.vcf`), SMS & MMS, Call history, and Installed app list (names, versions, IDs — not APKs), each toggleable; caches/`.thumbnails` skipped; OEM-blocked providers reported cleanly as skipped rather than failing the backup |
| 3874A | **ADB first, zero-setup MTP fallback**: reuses `scrcpy`'s `adb.exe` (USB or paired Wi-Fi) when ready; when USB debugging is off, offers a one-click "Files only (no setup)" copy over Windows' built-in Portable Devices (WPD) API, clearly labelled that contacts, messages and app list need USB debugging |
| 3875A | **Dated browsable folders + SHA-256 manifest**: streams to `.part` and atomically renames (safe to unplug and resume), records SHA-256 in `backup-manifest.json` for "Check backup", writes plain-English `summary.html`; uses NTFS hard links for unchanged files across dated snapshots and falls back automatically to a flat mirror + `_Replaced` history on exFAT/FAT32 |
| 3876A | **Upfront plain-English limits note**: expanded until the first backup completes (and always expanded in `summary.html`), collapsible after — clearly states that stock Android keeps app sign-ins, encrypted chats (WhatsApp, Signal) and private app data locked over USB; zero engine jargon in the UI |
| 3877A | **Small `IPhoneBackupProvider` seam now**: Android ADB now (and WPD MTP fallback under 3874A), leaving a clean plug-in point for iPhone/iPad later (candidate A7) via `libimobiledevice` (`idevicebackup2` encrypted backup + optional DCIM copy) as an optional LGPL-separated part/Spoke in `spokes.json` |

### Milestone B: Google's services, openly (microG in Aesop Fenestra)

microG (Apache-2.0, row 68) in place of Google's Play services, so more phone apps run in Aesop Fenestra: sign-in, push
notifications, maps. It lives in Aesop Fenestra (Erlbon/aesop-fenestra, another repository), never in Roda.

| Step | What | Where | Notes |
|---|---|---|---|
| B1 | Read microG: its parts (GmsCore and the pieces around it), its licence, and what it needs from the system (it must be allowed to stand in for Google's apps, which Aesop Fenestra would have to allow) | Aesop Fenestra | Needs the Aesop Fenestra repository in the session |
| B2 | microG's core running inside Aesop Fenestra; a short list of test apps that need Google's services (push, sign-in, maps) and which of them work | Aesop Fenestra | |
| B3 | Roda tells before install whether an app needs Google's services, and whether it works here | Roda | MSJW; the app's store page (2669A) |
| B4 | Where Play-only apps come from (the store question of 3ad, "As on the phone": a Play client such as Aurora Store, Google's terms to check) | Decision | Page: 2760-2769 |
| B5 | Signing in with a Google account, if the person wants one, as on the phone | Aesop Fenestra and Roda | Page: 2760-2769 |

Order: A first. It is almost all Roda's own code, and it brings the whole phone at once; B waits on Aesop Fenestra's
insides.

## Decided, not built

Every card the owner has decided that is not built yet, or only partly built, is in the tables below, never left to a passing mention in a review. When a card is decided, its row is added here. When it is built, its row moves to ["Built, still to try"](#built-still-to-try) further down if something is left to try, and otherwise leaves; its detailed row (in the section linked above each table) is marked built. A card with no detailed row is moved, never deleted, since its row is the only record of the decision. Detailed rows are never deleted.

Tidied on 23 Dec 2026 against main 6f317b5e, by reading the code, the merged PRs and the VM rounds in `shell-gap-analysis.md`; Roda was not run for it. 126 rows are left: 66 not built, 55 part built and 5 started or built with named work left. "Status not checked" at the end is not counted. A row can hold several cards. "Not found" means no hit in the code for those words. "Waits on" is what the roadmap's own row says. The effort word is the roadmap's own; a dash means the row gives none. How the list was checked before is under ["Earlier checks of the list"](#earlier-checks-of-the-list).

### Cards 3870-3877: user phone backups in the Phone room (20 Dec 2026)

Detail rows: [Milestone A](#milestone-a-your-phone-in-roda-screen-mirroring) ("User phone backups in the Phone room"). Spun off from Effigi: everyday user backups, not forensic imaging. Desktop build only (`#if !RODAPE`).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3877A (future iOS) | iPhone / iPad backup provider via `libimobiledevice` (`idevicebackup2` encrypted backup + optional DCIM copy) as an optional LGPL-separated part/Spoke in `spokes.json` | medium | Not built | Optional part + provider implementation | Candidate A7 (iPhone/iPad in the Phone room) |

### Left from the night review of 24 Dec 2026

The review's other fixes are in main (pull requests 647 and 648). The owner's answer to this one, on 24 Dec 2026, was "Later".

| Item | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| Night review 25 | Turning fast search on, or renewing its helper, starts `RodaSearchHost.exe` as administrator from the folder Aliquid runs from (its own, or beside `Roda.exe`), which the user's own programs can write to. A harmful program already running could swap the file just before the yes to Windows' question. What 2825 protects is the copy that runs afterwards, not this first start | medium | Not built | `AliquidClient.TurnOn` (`src/Roda.Common/AliquidClient.cs`) starts the helper from a protected copy, as Roda does for its other helpers (`src/Roda.Common/ProtectedFolder.cs`) | The owner's word |

### A desktop for each screen (16 Dec 2026, cards 2340A-2355C of 7-8 Dec)

Built on the owner's word of 16 Dec; it replaces 2870A's "screens have no numbers" at the PC. The main screen keeps
Windows' desktops; each other screen has Roda's own, hidden with Windows' cloaking. Where each hidden window belongs is
kept in `screen-desktops.json` in Roda's data folder. Tried on 17 Dec in a test VM with three screens (two of them
virtual), Explorer as the shell with Roda beside it: switching by dot, wheel, list and keys; new, rename, close; moving a
window to another screen, desktop or Windows desktop; picking another screen's desktop; a second Windows desktop; screens
off and back; quit, kill and restart; the tick; a room made and removed. **Not tried**: a real monitor unplugged, a real
PC's screens and everyday programs, a program running as administrator, RodaPE running (it builds).

| Cards | What | Status |
|---|---|---|
| 2343A | Any screen picks any desktop | Part built: a screen other than the main one brings any screen's desktop to itself. Windows' desktops show on the main screen only (2344A), so picking one elsewhere switches the main screen; picking a screen's desktop from the main screen switches that screen |
| 2340A | Every screen has its own number, a room too | Built and seen in a test VM 24 Dec 2026 (four screens, two of them rooms, before, during and after a remote session): a room showed the main screen's number; it now shows its screen's own, so four screens are 1 to 4 (the owner, 24 Dec 2026: "They should all have an unique number from 1 to 4"; this replaces 2340A's numbers after 4 for rooms on a screen of their own). In a remote session the desktop that stands for a screen has that screen's number (2870A) |
| 2341C | Screens numbered by place, kept by the monitor's id | Part built: changing the numbers on a drawing in Settings is not |
| 2345C | Cloaking; on an unknown Windows build, minimising with a line in Settings | Part built: on an unknown build the screens simply share one desktop |
| 2352A, 2353A, 2354C | Rooms and machines as desktops in a screen's row | Not built: a room still takes a whole screen, and its button steps through Windows' desktops |

### Dossier as Roda's file manager (16 Dec 2026, Dossier's questions 121B, 122A, 123A)

Decided on Dossier's decision page (Dossier's own numbers, not Roda card numbers; its record is the "Explorer mode" section of
Dossier's `CLAUDE.md`). Dossier opens as an Explorer-style window (`dossier.exe --explorer "<folder>"`, built in Dossier's build
2026-12-16#01) and stays a separate program.

| Question | What | Status |
|---|---|---|
| 122A | Dossier is a part on the Spokes page (Add, Update, Remove, from Dossier's GitHub release) | **Part built, Add not tried**: the owner chose that Roda runs Dossier's own setup (16 Dec 2026). The entry `dossier` in `spokes.json` has `"setup"` (Dossier's Inno AppId) and the asset `dossier-setup.exe`; the manager runs it silently into `C:\Roda\Dossier` with no optional tasks, has `unins000.exe` take it away on Remove, and refuses to add a second copy when Dossier's own setup already put one elsewhere (`PartFiles.RunSetup`, `RunUninstall`, `OwnSetupFolder`). Never run against a real setup. The block is gone: Roda only downloads a file that is in the release's `SHA256SUMS` (2319A), and Dossier's release v2026-12-17-02 carries both `dossier-setup.exe` and `SHA256SUMS` (seen 23 Dec 2026). Since 23 Dec 2026 a Dossier that its own setup put elsewhere shows as installed on the page (it was offered as not installed). Left: try Add, Update and Remove |

### Section 3az: The CSV/SQL client, Spoke-Quaero (16-17 Dec 2026, cards 3320-3329 and 3350-3356)

Detail rows: [section 3az](#3az-decided-the-csvsql-client-spoke-quaero-16-17-dec-2026-cards-3320-3329-and-3350-3356-all-answered).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3322A | A window from the Roda menu's Tools box; the Data room (3322B) later | small | Part built | A run in a live Roda; a line under programs | The next Roda release |

### Cards 3150-3155: One shell for every flyout menu (16 Dec 2026)

The owner, 16 Dec 2026: "none of the menus that fly out on the rail menu are using the same template. I want a mockup of the best possible menu, and that written down as instructions to use to change all the menus. Also remember that we can send most of these to the top menu bar, so the menus needs to survive being opened beneath as well." Scope, as he corrected it the same day: the template is only the shell (frame, title band, foot band, placement, closing). What each menu is for stays as built (Volume's stepped edge and stepped lines, Wi-Fi's link block and key panel, the mouse rings, and so on). Answered 16 Dec 2026: 3150A, 3151A, 3152A, 3153A, 3154A, 3155A. Not built, and not to be built from the decision page's drawings (the owner: the mockups did not do it for him); the look needs a new mockup, drawn from the real menus, before a build. Detail rows: the claim row of 3150-3159 in `docs/action-centre-handover.md`.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3150A | Every menu has a title strip, Volume and Brightness too (icon, name, the right end for its switch or a close cross) | medium | Started: `FlyoutFrame` and `FlyoutTitleStrip` built; Bluetooth, Volume, Brightness, Mouse and keyboard, Network, Keyboard layout, Clipboard and Search on them; Screen grabber, Power, Theme choice (real menus) and the Clock card (a hover card) have the strip; the right-click menu of every rail and bar icon (Move to ...) has it too | The shell, then each menu moved onto it | The owner's word to build; a mockup he accepts |
| 3151A | One row chrome: flat at rest, a thin line between rows, lit under the pointer; each row's content stays as built | medium | Started: `FlyoutRow` built, Bluetooth uses it; Keyboard layout and Network lists have flat rows with a hover lift; Clipboard rows are flat; Search results, the Wi-Fi and Bluetooth rows keep their own look until their content is touched | The shared row style; Wi-Fi's and Keyboard layout's stripes, Volume's hover box and Bluetooth's plain rows replaced | As 3150A |
| 3152A | One button look (the cut-corner button of Wi-Fi's foot), in a foot band any menu may have; Windows' own buttons in Bluetooth and Mouse and keyboard replaced | small | Started: `FlyoutButton` replaces NetButton (Network) and Windows' button (Bluetooth, Mouse); NetButton, ClipActionButton and ComputerButton are deleted; Search's View all results button keeps the theme's style | The shared style; the three similar buttons merged | As 3150A |
| 3154A | One height rule: as tall as the content, up to 70 % of the screen's height; only the body scrolls, title and foot stay | small | Started: the Clipboard's 370 cap, Volume's four program rows, Network's 560 and Search's 600 are gone (the frame's 70 % rule); Brightness, Bluetooth and Mouse had no cap | The rule in every menu (today 370, 440, 560, 600 and four program rows) | As 3150A |

Instructions for the builders: drafted outside the repository (scope, frame, parts, height, opening from the rail and the bar, closing, order of work); they go to `docs/` when a build is approved. Open: how the Clock card, the light/dark choice, the Wi-Fi scanner window and the right-click menus on rail items fit; I had not read them.

### Section 3an: A second icon set (12 Dec 2026)

Detail rows: [section 3an](#3an-decided-a-second-icon-set-the-user-can-choose-12-dec-2026).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| (chat) | A second icon set the user can choose | - | Part built | The drawings, the choice in Settings, most icons moved into the set | The owner's approval, group by group |

### Section 3am: Drive access of Roda's own (12 Dec 2026)

Detail rows: [section 3am](#3am-decided-no-folder-buttons-on-the-menu-bar-drive-access-is-rodas-own-12-dec-2026).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| (chat) | Drive access built by Roda itself; perhaps the partitions in the menu bar's vacated space | - | Not built | All of it | Mockups and the owner's choice |

### Section 3aq: The Machines panel (13 Dec 2026, cards 2910-2937)

Detail rows: [section 3aq](#3aq-decided-yes-the-machines-panel-13-dec-2026-cards-2910-2937). Added on 13 Dec 2026 when decided. Slice 1 was built the same day (the panel itself, tags, the Virtual machines, Outgoing connections, Incoming connections and Tools boxes, the band, search, Groups / A to Z, one Add button): its rows are marked Part built, and 2932A left this list. **Slice 2 was built on 13 Dec 2026** (the New machine window, Delete, the Windows 11 notice, copy or play as it is, Files on SSH lines, Open with, the Add menu's providers, the Remote Desktop setup window and the Tools lines for it and for mRemoteNG, MobaXterm and WinSCP); checked by unit tests and a Release build, no live Roda run, no Windows setting changed. **Slice 3 was built on 13 Dec 2026** (Containers, the Tailscale box and 2926A, running time and memory, folding boxes), checked by unit tests and a Release build. **Slice 4 was built on 13 Dec 2026** (cards 2970B-2981A, the owner's answers to the page `roda-machines-slice4`: Edit mode, pins in the band, the small buttons, database and file-server entries with their programs, the File transfer box, and the box colours on the Machines side and in the Settings window); checked by unit tests and a Release build, no live Roda run. Open: "Stop" on what Roda serves, uniTerm, and running time and memory for WSL and Windows Sandbox. The Programs menu's boxes took the colour setting on branch `claude/programs-box-colours` (2979B, in main). Card numbers: the Machines cards were first claimed as 2874-2901; main's see-through menus (2880-2889), mouse and keyboard (2890-2899) and cohesion pass (2900-2909) took the same numbers, so on 13 Dec 2026 (the owner: "a") these cards moved to 2910-2937, each old number plus 36, letters kept. The mapping is in section 3aq; his earlier answers (for example "2875A") are now 2911A. Effort words are the writer's estimate.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2923A-2926A, 2930A | One outgoing box with a mark per protocol; the running band shows name, marks, Show and Shut down (running time and memory for every kind later, 2924C); a running machine stays in its box (2925B); a saved Tailscale peer is one line (2926A); ways in as the first button plus small buttons Roda can vouch for | medium | Part built | Built in slice 1: one Outgoing box with an RDP or SSH mark per line; the band (name, mark, Show, Shut down or Stop); a running machine stays in its box and shows in the band (2925B). Built in slice 3: a saved computer that is also a Tailscale peer takes the peer's online dot and a "Tailscale" mark, and the Tailscale box lists only the other peers (2926A); a peer's line opens a menu (Remote Desktop, SSH, add to Outgoing connections, copy address) because Roda cannot tell which the peer has on; running time (QEMU, Hyper-V) and memory (QEMU) on the band's cards (2924C). Not run live: Hyper-V's `OnTimeInMilliseconds` was not read on a PC with Hyper-V. Built in slice 4 (2972B, 2974A, 2975A): a pinned machine stays in the band (dimmed with "Start" when off); small buttons Files (WSL, SSH), Screen and Quadrum (running QEMU). Missing: running time and memory for WSL and Windows Sandbox, other protocols | The panel |
| 2927A, 2934B | Incoming connections: a switch and setup window for Windows' own Remote Desktop (accounts, port, networks, who is connected) and outbound defaults (user, domain, display, sharing); Roda starts no server of its own for remote access; a list of what Roda itself serves, with Stop | medium | Part built | Built in slice 1: the Incoming box shows whether Windows' Remote Desktop is on and its port, and a running QEMU machine's SPICE port, read only. Built in slice 2 (2934B, written and unit tested, never run against Windows): the Incoming Remote Desktop line opens the setup window (on or off, port, accounts, networks, tailnet only, who is connected) and the outbound defaults (user, domain, full screen, monitors, clipboard, drives, printers; applied only to the .rdp files Roda writes). Windows Home is told plainly. Changes go through one elevated PowerShell (one UAC prompt per Apply). Missing: "Stop" on what Roda serves; the firewall and port edits are not tried live | The owner trying it on a PC where changing it is fine |
| 2929D, 2933A, 2936A | A Tools box (engine doors, Hyper-V Manager, multi-protocol programs such as uniTerm); a default program per protocol with "Open with"; imports only from the sources read today | medium | Part built | Built in slice 1 (2929D): the Tools box with the fix lines (Hypervisor Platform, Hyper-V access), "Roda's QEMU" (opens the Spokes page), "QEMU settings..." (until "use another QEMU" moves to the Spokes page), Hyper-V Manager, and "Get Roda's QEMU..." with no engine. Built in slice 2: the "Remote Desktop setup..." line; mRemoteNG, MobaXterm and WinSCP as lines when found on the PC (2933A); "Open with" on a remote line's "..." menu with "Use X for every Y computer" as the default per protocol (RDP and SSH only). Built in slice 4 (2978A): SSMS and DBeaver for database lines, WinSCP, FileZilla and File Explorer for file servers, with "Open with" and a default per kind. Missing: uniTerm (its exe name is not known), VNC and ICA viewers | The panel |

### Section 2: Decided Yes, depends on the VM test first

Detail rows: [section 2](#2-decided-yes-depends-on-the-vm-test-first).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 484 | Windows Settings, Task View and the notification centre when Roda is the shell | - | Part built | With Windows' app host (PR 473) Settings and the notification panel open as the shell (VM, 19 and 22 Dec). Task View (Win+Tab) still draws nothing (VM, 22 Dec); an overview of Roda's own is suggested in `shell-gap-analysis.md`, stage B | Its look is the owner's choice |
| 498 | Speed on a real desktop, measured | - | Part built | Idle wake-up numbers measured on a laptop (3af, `WakeTrace.cs`); gap analysis says start-up "not measured on a real desktop" | "depends on the VM test first" |

### Section 3: From Muelle

Detail rows: [section 3](#3-decided-yes-from-muelle-3-dec-ideas-only-our-own-c).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 933 | Bar hides only while the active window reaches under it | medium | Not built | No such mode in `Roda.Taskbar` | "Before 933" is 867 (auto-hide) |
| 934 | Replace a bar that has stopped responding (hung) | medium | Part built | `Watchdog.cs` probes Roda's windows and ends the whole Roda after a silent limit, then starts it again (14 Dec, not tried live). It does not replace one bar alone | VM: `fault kind=hang` |

### Section 3b: From the shell survey

Detail rows: [section 3b](#3b-decided-yes-from-the-shell-survey-4-dec-2026).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 867 | RodaBar auto-hide; keep bar shown while its menu is open | medium | Not built | Only Cairo's menu-bar auto-hide strings; none for RodaBar | "Before 933" |
| 872 | Minimise animation into the button | medium | Not built | Not found | "VM test" |
| 874 | Tray: own icon order by drag; dead icons removed | medium | Not built | Not found (a VM test row D01 only checks dead icons) | - |
| 877 | After Explorer restarts: re-initialise window list, re-read shell flag | small | Not built; tried live 17 Dec (D05, Roda beside Explorer): Explorer ended and started twice, bars and window buttons stayed right, Windows' taskbar stayed hidden, so nothing needs building for that case; Roda as the logon shell with Explorer coming back not tried | **Looked at 16 Dec 2026, not built: it is not small, and the code cannot show what breaks.** ManagedShell already covers part: its `TasksService` sets the taskbar-list window again on `TaskbarCreated` (read in the source clone, 0.0.381), `ExplorerHelper`'s `taskbarMonitor` hides Explorer's taskbar again when it returns (field present in 0.0.374), and Roda reopens its bars on `TaskbarCreated` (`AppBarWindowService`). Left: the window list is not re-read (RodaBar's own once-a-second sweep may cover it) and `EnvironmentHelper.IsAppRunningAsShell` is set once at start (`RodaApplicationInitializationService.InitializationRoutines.cs:49`); re-reading it would change the work area, the Win keys and more while Roda runs, which needs a decision. Test row D05 (`dev/vm-shell-test`) ends Explorer under Roda and shows what, if anything, is lost | VM round (D05) |
| 878 | Programs menu: often-used first, "Most used" on top | medium | Part built; counts tried live 17 Dec (count file right) | **Counting and ranking built 16 Dec 2026** (`LaunchCounts.cs`): Roda counts each start where it starts a program (`AppGrabberService.LaunchProgram`, `LaunchProgramVerb`; file `programs-used.txt` in the data folder), adds Windows' own UserAssist count (the largest of the shortcut's, the program file's and the Store app's id), and ranks the search results by it after "starts with the text": the Programs menu search, and the box and Alt+Space search (which had no ranking before). On this PC Windows' lists hold one nonzero program count (checked 16 Dec), so Roda's own count is what grows. **Not built: the "Most used" group on top.** The card put it "above Recently installed", which the menu no longer has: the empty menu is now the icon strip (taskbar pins, desktop, own picks) and the category sections. Whether the group is a row of icons beside the pins or a first section is the owner's choice | - |
| 883 | Resolve MSI-advertised and shell-item shortcuts | small | Part built, not tried live | **MSI part built 16 Dec 2026** (`AppGrabberService.ResolveAdvertisedShortcut`): when a shortcut names no program file (empty, missing or not a program), `MsiGetShortcutTarget` and `MsiGetComponentPath` give the installed program. Shell-item shortcuts (no file path at all: Store apps, Control Panel items) are not resolved; they stay listed and start through the shortcut | - |
| 890 | Test tool: do Windows' own network, volume, battery, clock and Quick Settings panels open from Roda | medium | Part built | The VM script has been run: Quick Settings (Win+A, `ms-availablenetworks:`) and the notification panel (`ms-actioncenter:`, with the app host) open as the shell (22 Dec). No result recorded for the volume, battery and clock panels; no "use what works" code | A VM round |
| 902 | VM round also checks Win+K, Win+P, safely-remove, dead tray icons, Win+V, and more | small | Part done | Answered: Win+K, Win+P, Win+V, Win+arrows, Win+Z and reading notifications work (VM, 13 to 22 Dec). Left: safely remove hardware, dead tray icons, the volume pop-up | A VM round; a real PC for the USB stick and sound |

### Section 3c: From PowerToys

Detail rows: [section 3c](#3c-decided-yes-from-powertoys-4-dec-2026).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 915 | VM round: install PowerToys with Roda as shell | small | Not built | Test only | VM round |
| 918 | **"This file is in use"**: when a delete or move on the desktop would fail because a program holds the file, a box names the program, with End task and Try again. Windows' own part tells Roda nothing when it fails and shows a box of its own, so Roda looks first and does not hand a held file to Windows: one box, not two. Files that are free go at once. End task puts the program in front, so that its question about unsaved work is seen, and asks it to close; End now, on the same button two seconds later, stops it. Windows' core tasks, services, File Explorer and Roda itself have no button. Windows' Restart Manager says who holds a file, but not a folder: for a folder, and when it names nobody, Windows' own box comes as before (`FileHolders.cs`, `FileInUse.cs`) | medium | Built 25 Dec 2026 | Tests cover a file another program writes to, a running program's own file (stops a delete, and so a move to another drive, not other moves), that only the held files wait, that Roda, services and Explorer are not offered for ending, and that a double-click does not end by force. The box was drawn off screen in Metal Light and Dark, English and Norwegian. In the test VM the first version worked with the Delete key, the right-click menu and Cut and Paste, and no box of Windows' came too; a program's own question came behind the box. The second version, the same day: the question comes in front, also from a minimised program; a double-click ends nothing; dragging works; a folder with an open file gives only Windows' box; a program run as administrator can be ended with End now. Not tried: Word, a network drive | A release |

### Section 3e: From the GitHub sweep

Detail rows: [section 3e](#3e-decided-yes-from-the-github-sweep-4-dec-2026).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1304 | Mouse and headset batteries (BLE 0x180F, Windows' own level); Logitech's mice and keyboards over HID++ (12 Dec 2026) | medium | Part built | 935 asks for the same. Logitech: built, in main (2890C, 2891B, 2892A: `MouseMenu`, `LogitechDevices.cs`), not tried on a real device; other brands: no Bluetooth battery code | Logitech: a try with a real mouse and receiver (the VM needs USB passed through) |
| 1308 | Safety journal: write down before moving or hiding another program's window | small (in each card) | Not built | No journal; the cards that need it (931, 904, 905) are Later | - |
| 1309 | VM round: kill Roda with a maximised window; does the dead bar's space stay reserved | small | Not built | Test only | VM round |

### Section 3f: Action centre (now status panel)

Detail rows: [section 3f](#3f-decided-yes-rodas-action-centre-5-dec-2026-cards-1760-1768).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1768 (part) | Do not disturb also on in screen sharing | small | Part built | The rule exists (`AlertCenter.SetScreenSharing`), but no caller detects screen sharing | Handover: "urgent alerts during screen sharing were never confirmed" |
| - | History kept across restarts | - | Part built | Kept: Roda's error alerts (`AlertCenter.PersistErrorAlerts`) and Windows' notifications (3274B, `ToastHistoryFile.cs`). Roda's other alerts: no save found | Handover "Not built" list |
| - | Settings page for the per-alert "may toast over a fullscreen app" rule and for thresholds | - | Not built | Fixed in code; not found in settings | Handover "Not built" list |

### Section 3g: Feature go-through

Detail rows: [section 3g](#3g-from-the-feature-go-through-5-dec-2026-cards-1611-and-1620-1659).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1629B | Menu-bar search box becomes the launcher: programs, files, sums, commands; Alt+Space grows it | large | Part built | Alt+Space opens the search in the centre of the screen, and sums are worked out (3ak). Missing: learning what you pick (Launchy's feel), and saying which program holds Alt+Space when another one does | - |
| 1653A | Screen readers and keyboard-only use | medium | Part built | Some work exists (`AccessibleNames.cs`, `AccessibleBorder.cs`, names on controls); no full pass | "before a release that is called finished" |

### Section 3h: Accipio and virtual machines

Detail rows: [section 3h](#3h-decided-yes-accipio-and-virtual-machines-6-dec-2026-cards-1781-1792).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1781A | Accipio JSON channel: downloads on the menu bar, alerts, link drop | medium | Not built | No Accipio code in `src` (only a program-list line) | - |
| 1791 | VirtualBox machines in the Machines menu via `VBoxManage` | medium | Not built | Not found | "after the containers (1944D, 1958B)" |
| 1792 | VMware Workstation machines via `vmrun` | medium | Not built | Not found | "after VirtualBox (1944D)" |
| 1782B (part) | Each Hyper-V and WSL machine on its own virtual desktop | medium | Part built | The Machines menu and its alerts are built; `src/Roda.Machines` and the Machines menu never call the virtual-desktop service | - |

### Section 3j: Other users and remote desktop

Detail rows: [section 3j](#3j-decided-yes-other-users-and-remote-desktop-6-dec-2026-cards-1809-1813).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1809C | Programs run as another user; VM as another user; second session over remote desktop on multi-session editions | medium | Part built | "Run as another user..." is in the program panel (`AppBarPanel.xaml.cs`, `runasuser`). Not found: the same line in the launcher, the multi-session detection | The launcher is 1629B |
| 1812C | Connections into this PC: alert, setting that lets others in, Roda as shell inside an incoming session | medium | Part built: the setting to let others in (`RemoteDesktopSetup.cs`) and the incoming-session alert (`IncomingSessions.cs`) are built; Roda as the shell inside an incoming session is not (audit of 21 Dec 2026) | `fDenyTSConnections` is only read (info stamp); no setting, no alert | VM check of Roda as shell in an incoming session |

### Section 3k: Wallpaper and signing in

Detail rows: [section 3k](#3k-decided-yes-wallpaper-and-signing-in-6-dec-2026-cards-1850-1864).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1850B | Roda's own wallpaper page, same beside Explorer and as shell | medium | Part built | Only the wheel wallpaper and day cycle (`Settings.Wallpaper.cs`: wheel switch, bars follow day, picture list). No general wallpaper page | - |
| 1851C | Several screens: same picture on each, a picture per screen, or one spread | medium | Part built | `WheelWallpaperService` sets one picture on every screen, fitted. No per-screen picker, no span | With 1850B |
| 1852A | Wallpaper per virtual desktop | small | Not built | Not found | "With 494" (494 itself is built) |
| 1853A | Slideshow from a folder | small | Not built | Not found | - |
| 1854A | Solid colour wallpaper | small | Not built | Not found | - |
| 1855C | Desktop icons on more than one screen | medium | Not built | Not found | - |
| 1856B | Lock-screen picture and sign-in look | small | Not built | Not found | "After the wallpaper work" |
| 1859A | "Start Explorer for this session"; uninstaller resets every user | small | First half built 25 Dec 2026 and tried in a virtual machine the same day: "Start Explorer for this session" stands in the Roda menu while Roda is the shell. Roda asks first, its watchdog starts Explorer when Roda has ended, and starts Roda again if Explorer does not come; the setting stays | **Left: the uninstaller.** It still makes Explorer the shell again only for the user who uninstalls; another user on the PC who had chosen Roda gets a black screen. It needs administrator rights and each user's registry | The uninstaller; a release |
| 1861B | As shell, start Store apps' tasks and run Active Setup, checked against the "not wanted" list | medium | Not built | Only a survey in the VM script | VM survey first |
| 1864A | Start-up screen from sign-in until bars are ready | small | Not built | Not found | "After the VM test" |

### Section 3l: Machines menu and feature desktops

Detail rows: [section 3l](#3l-decided-yes-the-machines-menu-and-feature-desktops-6-dec-2026-cards-1930-1951).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1937C-1941B | Feature desktops (rooms) of every kind | large | Part built | Media, Web page, AI and Games rooms exist (`FeatureDesktopHost.*.cs`). The Machine room shows "The machine list... (later)" (`FeatureDesktopHost.cs:447`); a Hardware kind constant exists with no page | Still to come: site apps, changing the lists, and the Machine and Hardware kinds (3m; the AI kind is built, 3n) |
| 1950A | Roda's own remote desktop window on Windows' remote desktop part; FreeRDP tried first | large | Part built | The window is built: Spoke-Quadrum holds Windows' own remote desktop control through `Devolutions.MsRdpEx` (`src/Quadrum/Rdp/RdpSessionHost.cs`, on its main and in its release v0.1.5; read 24 Dec 2026). Not built: the later step, a window of Roda's own on FreeRDP's core (2107A) | The trial of IronRDP (4251A) |

### Section 3m: Feature desktops (rooms)

Detail rows: [section 3m](#3m-decided-yes-feature-desktops-6-dec-2026-cards-1960-1973).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1962A | Streaming sites as site apps on the media desktop | small | Not built | `KindPrograms.cs` comment: "Site apps (1962A) need the window's app id and come with the profiles" | Roadmap: "Still to come: site apps" |
| 1967B, 1968A | Hardware page of tiles; LibreHardwareMonitorLib with PawnIO; sensor helper | medium | Not built | No page, no sensor helper; the same helper is what a real CPU temperature (1770) waits on | - |
| 1973C | Small USB screens as feature desktops | small | Not built | Not found | - |
| 2160C | Kinds and profiles added from a file; plug-ins later | medium | Not built | Not found | "Plug-ins with code come after Media and AI are compared" |
| 2161B | Standard written up: profile format and a kind file | small | Part built | `docs/ai-client-profiles.md` covers AI profiles; no kind-file standard | With 2160C |
| 2162A | Kinds and profiles from others come as files; Roda asks first | small | Not built | Not found | "No catalogue yet" |

### Section 3n: AI desktop and the one template

Detail rows: [section 3n](#3n-decided-yes-the-ai-desktop-and-one-template-for-every-kind-6-dec-2026-cards-1975-1991).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1982C | An MCP server of Roda's for users (read-only first) | medium | Not built | Only the developer MCP (`dev/Roda.Mcp`, 1805A) exists | Tools that act are Later (section 4) |
| 1988A | One profile format for every kind | small | Part built | AI list comes from profile files; the build handover says 1988A's move of media's list (`KindPrograms`) into profile files is not done | - |
| 1980C, 1990A (part) | "Send to" from the app bar's right-click menu; dropping on the AI screen or its mark | small | Not built | Handover: not built are "Send to AI" in the app bar's right-click menu and dropping on the AI screen or its mark ("neither exists yet"); no code found for either | - |

### Section 3r: Containers and the Linux desktop in WSL

Detail rows: [section 3r](#3r-decided-yes-containers-and-the-linux-desktop-in-wsl-6-dec-2026-cards-1953-1959-and-2100-2104).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1959C, 2100A, 2103C | A container's back end and front end, compose projects opened together | medium each | Not built | Until then a click on a container opens its shell in Windows Terminal, starting it first | Feature desktops (step 3 of 1942A) |
| 2101B, 2104B, 2102B | Linux desktop helper (xrdp in WSL; Xfce, KDE, MATE); WSL desktop in Roda's remote desktop window | medium / small | Not built | Not found | "after step 2 of 1942A" (Roda's own remote desktop window, 1950A) |

### Section 3t: What the menu bar is for

Detail rows: [section 3t](#3t-decided-yes-what-the-menu-bar-is-for-7-dec-2026-cards-1924-1929).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 1927A | Now Playing item on the menu bar | small | Not built | `MediaSessions.cs` is used by the media desktop only (gap analysis: "`MediaSessions.cs` on the media desktop only") | - |
| 1928A | A » button for what does not fit on the right side | small | Part built | With the status panel on, what does not fit shows on its rail until there is room, tray first (20 Dec 2026). No » button; with the panel off the right side is still cut off | - |

### Section 3v: The status panel and the menu bar's pop-ups

Detail rows: [section 3v](#3v-decided-yes-the-action-centre-and-the-menu-bars-pop-ups-7-dec-2026-cards-2360-2363).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2361A | Windows' pop-up banners off while the panel is open; second half: Windows' notifications as cards in the panel | small | Part built | Second half built (3270A-3277B, `WindowsToastAlerts.cs`; it needs no package identity). First half: tried 7 Dec and taken out (Windows ignores the setting); since then a tick hides Windows' banner for chosen apps always, marked experimental, not only while the panel is open. The owner, 25 Dec 2026 (4326K): that is enough, so the first half is closed | - |
| 2362A | Bluetooth on/off and paired devices; brightness per screen (DDC/CI) | - | Part built: Bluetooth on/off (`Radios.cs`) and per-screen brightness (`QuickSettings.cs`, `ScreenMonitors.cs`) are built; the paired-devices list is not (audit of 21 Dec 2026) | No Bluetooth radio or brightness code in the panel (slots exist as dimmed stand-ins) | "Until then neither icon is shown" |

### Section 3y: Tailscale, calendars, providers, tasks (no cards yet)

Detail rows: [section 3y](#3y-decided-yes-tailscale-in-the-network-item-provider-sign-in-calendars-and-tasks-9-dec-2026-no-cards-yet).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| (none) | Tailscale and headscale in the network item | medium | Not built | Not found (the info stamp reads a Tailscale row only) | "settled in the build thread" |
| (none) | Calendars in the clock: .ics subscription, CalDAV, Google, Microsoft 365 | medium | Part built (24 Dec 2026): .ics files and iCal addresses (https, webcal) with their repeating events (Ical.Net), and Google Calendar read only through Spoke-Ego 0.2.0, all on one 15-minute timer | CalDAV and Microsoft 365. Google not yet run against Google itself | Spoke-Ego 0.2.0 released; the owner's Google registration file |
| (none) | Sign in to major providers from the user page | small | Part built (24 Dec 2026): Google, in the You panel (Spoke-Ego 0.2.0) | Microsoft, Apple and CalDAV servers | - |

### Section 3z: Spoke-Ego (cards 3850A-3858A)

Detail rows: [section 3z](#3z-decided-yes-the-identity-store-and-approvals-spoke-ego-9-dec-2026-cards-3850a-3858a).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3850A-3865A | Spoke-Ego v1: local encrypted vault (AES-256-GCM + DPAPI + Windows Hello), named-pipe grants & PID/path/SHA-256 caller check (`callers.json`), live `approval.prompt` UI (`EgoApprovalWindow`), hash-chained audit log, automatic one-time migration from interim Credential Manager, `spokes.json` entry, and 320 DIP You panel UI (with KeePassXC/Bitwarden Option 1 link); OAuth, SSH agent, TPM sealing, backup and non-account approvals deferred | large | Built and released (Spoke-Ego v0.1.1, 23 Dec 2026). Google sign-in (OAuth 2.0 with PKCE; the refresh token stays in Ego, Roda gets tokens that last about an hour) built in Spoke-Ego 0.2.0 with the You panel's Google section, 24 Dec 2026; 0.2.0 not released | Live smoke test on Windows (Windows Hello, `You` panel, migration), a real Google sign-in, Spoke-Garrio/Quaero client wiring, release code signing (`WinVerifyTrust`), `SharpFuzz` and outside review | - |

### Section 3aa: Remote desktop both ways

Detail rows: [section 3aa](#3aa-decided-yes-remote-desktop-out-of-this-pc-and-into-it-9-dec-2026-cards-2560-2579).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2575D (updated by 2911A) | A way in where Windows has none: OpenUU Session-0 (MIT) vs FreeRDP shadow server probe (replaces AGPL RustDesk in the probe) | medium (probe) | Not built | Probe not run yet | A Windows Home VM |
| 2577B | RodaPE connects out through Roda's own FreeRDP client | small | Not built | Not found | "once it is built" (Roda's own client) |
| 2870A, 2871A, 2873A | The PC's screens in an incoming session: each missing screen becomes a desktop with the screen's own number (since 24 Dec 2026; the next free one before), the main one shown, the others through the desktop button's list, with a live picture on hover | large | Partly built (13-14 Dec 2026; the desktops tried in a test VM with a remote session 14 Dec, with four screens 24 Dec, the live picture seen there in a remote session 16 Dec) | Built: the note of each window's screen, and the desktops made and undone (`FeatureDesktopHost.SessionScreens.cs`); the live picture beside the desktop list (2871A, `DesktopPreview.cs`). Not built: a room on its own desktop (1972A) | 1812C; 1972A |
| 2579A (and Proxmox part of 2580B) | VNC computers opened in Quadrum or a viewer on the PC; Proxmox machines | small, then medium | Part built | VNC kind in `Roda.Machines` and `Quadrum.exe` (`MarcusW.VncClient`, MIT) + QEMU `-vnc` built (13 Dec 2026, `2940A`); Proxmox not built | Proxmox |
### Section 3ad: Android room

Detail rows: [section 3ad](#3ad-decided-yes-the-left-bar-as-a-room-manager-android-apps-its-first-room-10-dec-2026-cards-2650-2669).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2664C | A running Android app docked in the left bar | large | Not built for Android apps; built for the phone's screen (12 Dec 2026), whose panel widening (`AppBarPanel.SetWidth`) and placing (`PlaceDocked`) an Android app can reuse | Only the constant `AesopFenestra.Docked` on the Android side | "Needs a docked (borderless) window in Aesop Fenestra" |
| 2669A | "Get apps" view (F-Droid) drawn by Roda | medium | Not built | Only the constant `AesopFenestra.FDroid` | "Needs 2653C built in Aesop Fenestra" |
| 2730A-2735A | The Programs menu's slider between Windows, Linux and Android: three stops, "Windows · Linux · Android", a set-up offer where Linux is missing, opens where left, search everywhere with tags | medium | Not built | Everything; which programs are Linux ones (WSLg's Start-menu entries) to check on a PC first | - |

### Section 3ah: The Code room's job dispatcher and quota strip

Detail rows: [section 3ah](#3ah-decided-yes-the-code-rooms-job-dispatcher-and-quota-strip-11-dec-2026-cards-2750-2755).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2750A | The dispatcher's code lives inside Spoke-Struo, created when the build starts | - | Part built | The repo exists (12 Dec 2026, github.com/Erlbon/Spoke-Struo, Apache 2.0) with the test scripts; in Roda as a submodule (Spokes/Spoke-Struo, 12 Dec 2026), which nothing in Roda builds or calls; the dispatcher stays PowerShell (the owner, 13 Dec 2026: keep it and finish it, no program; cards 2982B-2986C) | - |
| 2751A | Quota numbers: measure first what a program outside the Claude app can read; then build the strip | - | Part built | Measured, and the strip is built on the Code room's bar (12 Dec 2026, see section 3ah). Missing: the status-line feed is not switched on in the user settings, so the strip reads "Quota unknown" until it is; the app's own account (not read); per-model weekly numbers (no source) | - |
| 2752B | A job may carry a quota limit ("do not start while the 5-hour limit is above 80%", or "wait for the reset") | - | Part built | Built 12 Dec 2026 in Spoke-Struo (`quota-limit.ps1`: a limited job starts only on a fresh quota reading, else it is held with the reason) and shown in Roda's Jobs list (the limit and why it is held). A limit is set from the Jobs list's New job form (12 Dec 2026) or by `enqueue-claude.ps1`. The status line feed was switched on in the user settings on 12 Dec 2026; no real reading has been seen yet (until one arrives a limited job is held as "no quota reading") | 2751A (the quota source) |
| 2753A | Claude Code gets the first adapter; other agents run as plain commands until asked | - | Part built | Built in Spoke-Struo (12 Dec 2026), tested with a stand-in for claude and run once with a real prompt (a Haiku "ok", the owner's yes). Not yet seen: the status-line script in a live terminal, and a job started from Task Scheduler | - |
| 2754B | An agent prompt job waits for your OK in the Code room; scripts start on their own | - | Part built | The dispatcher skips a Claude Code job until `allow-job.ps1` has set Allow (Spoke-Struo, 12 Dec 2026). The Jobs button on the Code room's bar (his pick "A, Jobs button", 12 Dec 2026) lists the queue with Allow and Cancel, and Spoke-Struo has `cancel-job.ps1`. A real Claude job ran through Task Scheduler on 12 Dec 2026 (queued, held for Allow, allowed, started by the tick, answer "ok"). Missing: seeing the list in a running Roda, and the dispatcher proper (the test task runs the script from a scratch checkout) | - |
| 2755A | The scheduled task runs only while the user is logged on | - | Part built | The prototype's `install.ps1` registers it that way; the dispatcher stays PowerShell (the owner, 13 Dec 2026: keep it and finish it, no program; cards 2982B-2986C) | - |

### Section 3al: Roda's folder, anywhere you choose (12 Dec 2026, cards 2770-2774)

The owner, 12 Dec 2026, on seeing the Spokes page offer `%LOCALAPPDATA%\Programs\Spoke-Generalmajor`: "Did I not state I wanted a /Roda/ folder for all content like this?", "We should be able to choose whether it is C or D. We need to be able to put that folder anywhere the user asks", and why: "This is a change to make it less Windows-like, and more portable". It follows 2642B and 2654B ("Use Rodas folders. I hate %userprofile% from windows. We want to put stuff down to the root where we can copy it manually if we want to."). **It overrides 2625B** (Spokes in `%LOCALAPPDATA%\Programs\Spoke-<Name>`) and **2642B's last line** (settings and logs stay in `%LOCALAPPDATA%\Roda` and `%APPDATA%\Roda`). Answered in chat (no page), 12 Dec 2026.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2771B | Spokes go in the Roda folder's `Spokes` subfolder: `<Roda folder>\Spokes\<Name>` (e.g. `D:\Roda\Spokes\Generalmajor`); Spoke-Sincere moves there from `%LOCALAPPDATA%\Programs` | medium | Part built | Built (12 Dec 2026, step 2): the list's `programs:Spoke-<Name>` now means `<Roda folder>\Spokes\<Name>` (older Rodas reading the same list keep the old place), with Roda's permissions as QEMU's folder; the old place is still looked in, and a Spoke Roda put there moves at its next update. Left: moving Spoke-Sincere (put there by its own setup) and Spoke setups of their own defaulting to the new place (in each Spoke's repository); a Spoke's settings and data (`data:Spoke-<Name>`) stay in `%LOCALAPPDATA%` until 2774B | - |

### Section 3bc: Rooms: tabs in the Games room, and tray icons by room (17 Dec 2026, cards 3700-3706)

Decided in chat on 17 Dec 2026, no decision page; the words in the table are the owner's. His reason for rooms: "collecting all the similar content in one location, and also try to avoid extra programs that eats ram and power. A lot of wrappers does this." Projects looked at for these cards are in `docs/INSPIRATION.md` (GithubLauncher, Wintainium, LocalDesktopStore, Slate, Pavise; Playnite was already there). Where a "Missing" cell says what exists, it was read on `main` at `92e24813` and in Spoke-Otium at `83185bf` on 17 Dec 2026, in the code only; no Roda was run.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3700A | Windows tray icons show only where they are relevant, and some belong to one room only: "We would have all the tray applications ONLY where they are relevant, so some might just be for a single room"; "I hate them taking up space" | - | Part built | 17 Dec 2026, answer A (a room's icons show in that room's bar): each icon in the tray list (3707A) has a room box ("Main tray" or a room). An icon with a room shows in that room's feature bar (right end, left of the layout button) and not on the rail or in the menu bar's tray; the list still shows every icon (`TrayRoomIcons.cs`, `RoomTrayIcons.cs`). Built and tested for the rule only; not seen in Roda. Open: which icons start in which room (only Discord with Garrio, 3701A, and the VPNs, 3702A, are answered), and whether an alert on a room icon reaches the rail | - |
| 3701A | Discord is not in the global tray: "It belongs to the some room with garrio" (the chat room) | - | Not built | The chat room and Garrio's place in it (garrio engine decisions); 3700A | 3700A |
| 3702A | The vital VPNs are built into Roda as standard; a VPN "might be in the hardware room". Tailscale and headscale are built in already (3y). Netbird: "Not at this stage, no" | - | Part built | Tailscale is in the Machines panel (3aq). The Hardware room has no page (1937C-1941B). Netbird stays an ordinary program with its own tray icon, hidden under 3700A | 3700A |
| 3704A | Each tab has its own library: "each of these tabs has a different library" | - | Part built | 17 Dec 2026: the library switch has four tabs, Steam, Consoles, ScummVM and DOS (`LibraryArea`). Consoles shows the games with no ScummVM or DOS record (and the ones Roda could not place), ScummVM and DOS show theirs, each with its own empty text; the pad's B steps through them. The chosen tab is kept (`area` in the room's settings; the old two-way `consoles` value is dropped, so a room starts on its default once). Built, not seen in Roda. Not built: a tab for each emulator inside Consoles (ares, libretro), and DOSBox and ScummVM as running-program tabs are separate (3706A) | 3703A |

Not decided, from the same talk (Claude's critique, no answer from the owner yet):

- The separate game volume mixer. The owner: "I also think it might be smart with a seperate game volume mixer, but critique me in that and everything else". The critique was a Games slider apart from the system volume and background tabs muted, inside the existing volume control, not a mixer window of its own.
- Whether a hidden tray icon's alert breaks through to the global tray (a dot on the tray button), and whether the tray keeps one small button or none. 3707A built the rail's button with a dot for any change of an icon that is only in the list; telling an alert from an ordinary change is still untried. Whether Windows lets Roda tell an alert from an ordinary icon change has not been tried.
- Which room each tray icon goes in. Only Discord and the VPN are answered; a proposed list for the rest (read from `HKCU\Control Panel\NotifyIconSettings`, which also holds old entries) was given, with no answer.

### Section 3bd: Games room ideas from Vela (22 Dec 2026, cards 3980-3985)

Vela (https://github.com/novaprod/Vela, MIT) is in `docs/INSPIRATION.md`. Decided on the page "Roda: ideas from Vela" on 22 Dec 2026: 3980A 3981A 3982A 3983A 3984B 3985B, every one the recommendation. None is built. The state of Roda's Games code was read in `src/Roda.FeatureDesktops/Games` on `main` only.

| Card | What | Effort | State | Missing |
|---|---|---|---|---|
| 3980A | A Roda menu over a running game, opened by a hotkey and the pad's Home button: Resume, Close game (asks nicely, then forces), Volume, Back to the Games room, Sleep. It gives the focus back (3706A) | medium | Part built | 22 Dec 2026 (PR 551, in main): Ctrl+Alt+Home with a game in front opens the menu (Resume, Close game, Volume, Back to the Games room, Sleep the PC); Close game asks, waits 8 seconds, then ends the process tree (`GameMenuWindow.cs`, `GameClose.cs`). Tests pass for Close game only; not tried over exclusive full screen. 23 Dec 2026: opened over a web game in the test VM (Resume, Close game, Back to the Games room); it had never opened on a PC with no speaker, fixed. 22 Dec 2026, the owner: "Yes, open the menu": the pad's Guide/PS button, or Select and Start together (`PadAction.Leave`, SDL3 `PadReader` in Spoke-Otium), now opens this menu over the game in front, for any game, where 3332A made it close a console game; the pad moves in the menu with the D-pad, A and B (`OnPad` in `FeatureDesktopHost.Consoles.cs`). Close game for ares still goes through ares's own session so it saves. Built, never tried with a real pad or in a running Roda. Not built: a button on screen for the pad's press (the menu opens only from the pad or the hotkey) |
| 3981A | Roda counts play time itself for games it starts, in every tab, and knows which processes belong to the game, so Close game works everywhere. Steam keeps Steam's own numbers; games started outside Roda are not counted and are marked | medium | Part built | 22 Dec 2026: Roda adds the time between a console, ScummVM or DOS game's start and end to `Games/playtime.json` and shows it in the game's line (`PlayTime.cs`); Steam games keep Steam's numbers. Close game already works for every tab through 3980A. Tests pass for the store and the line; never seen in a running Roda. Not built: a "not counted" mark (Roda lists only games it starts, so none can be outside), and time is lost if Roda quits while a game runs |
| 3982A | A game page with no account, opened from a row: description, requirements, reviews, players now, news, screenshots, Steam achievements. Setting "Look up game information online", on by default, sends only the game's number or title; cached; nothing runs unless the page is opened. Not checked: that Steam's public pages allow this use | large | Part built | 22 Dec 2026: a "Game page" button and menu line on Steam games opens a window with description, developer, release, genres, players now, recommendations, Metacritic, minimum requirements, three screenshots and the latest news from Steam's public pages (`GameInfo.cs`, `GamePageWindow.cs`); cached an hour, old text kept when a refresh fails; the Games menu has "Look up game information online" (on by default, off shows only the cache). Only the game's number is sent. Tests pass for reading the answers and the cache; never opened in a running Roda. Missing: review verdict and quotes (Steam's reviews address returned its front page, not data, on 22 Dec 2026), the player's achievements, the trailer, the player's language (English only), and pages for non-Steam games |
| 3983A | One tab per store (Epic and GOG first), each reading that launcher's local files; a game starts through its launcher. Which stores he uses is not on record. Touches the tray-by-room cards (3700A) | large | Part built | 22 Dec 2026: Epic and GOG tabs beside Steam's, each its own list (`StoreLibraries.cs`, `GameLibraryWindow.cs`). Epic is read from `ProgramData\Epic\EpicGamesLauncher\Data\Manifests`, GOG from `HKLM\SOFTWARE\WOW6432Node\GOG.com\Games`; both read again when the tab is turned to; nothing is sent. Play: Epic through the launcher's own link, GOG by starting the game's program directly (Galaxy need not run). A running store game is held on the games screen, gets a library tab and is closable from the 3980A menu like Steam's. Tests pass for reading the files; the file formats are written from what the launchers are known to leave, and no Epic or GOG game was on the PC this was built on, so none of it has run on real data or been seen in Roda. Missing: Xbox, EA, Ubisoft, Battle.net and Riot tabs; pictures (a gradient and the name stand in); play time and last played; a game installed while the tab is showing appears only on the next turn to it; the tray-by-room question (3700A) for the launchers' tray icons |

### Section 3be: The power tools menu, in place of Win+X (22 Dec 2026, cards 3986-3992)

The menu is built (see "Built, still to try" below); this is what is left.

| Card | What | Effort | State | Missing |
|---|---|---|---|---|
| (chat) | Icons on the lines, as the other Roda menus have | small | Not built | The owner's word on whether they are wanted |

### Section 3bh: Open code for the whole desktop, from the GitHub crawl (24 Dec 2026, cards 4250-4279)

Page "roda-github-crawl" (outside the repo), all 29 cards answered on 24 Dec 2026. The owner: "the main goal is to have a full spread of open-source code that covers the entire windows desktop without any commercial microsoft code (open.sourced microsoft code is fine)". The texts are the page's own words to the owner. 4270 to 4279 were asked as 4240 to 4249; they moved because the docked Android apps had those numbers first. The cards that are built have their rows in ["Built, still to try"](#built-still-to-try). 4263K, a live view torn off from a program: the owner chose to keep things as they are.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 4250B | **Frames per second in games**: Nothing over the game. The number stands in the game menu when you open it. When you stop playing, the game's line in the Games room shows the average and the lowest. | - | Not built | - | - |
| 4251A | **Remote Desktop without Microsoft's part**: Try IronRDP first, in the VM, in the window Quadrum has now. If it holds, the closed part goes, and the window around it stays as you know it. If not, the FreeRDP window follows as decided. One download of 12.7 MB. | - | Not built | - | The trial in the VM |
| 4252A | **Reading the text in a picture**: RapidOcrNet inside Fanum (12.8 MB, plus two parts it needs). The same menu line, and no language to choose for those four. First a trial: ten of your own grabs, read by both. It takes over only if it reads as well as Windows does. | - | Not built | - | The trial with ten grabs |
| 4256A | **Searches that stay open**: Find files gets a button, Keep this search. You give it a name, and it becomes a line in a box of its own in the Files menu. A click runs it and shows the list. Right-click: Edit, Rename, Remove. | - | Not built | - | - |
| 4266B | **WinRust: read it or leave it alone**: Read it like any other open project: for ideas, and for small pieces of code with their licence text kept. The licence allows it. The people behind it may still see it as a use they said no to. | - | Decided; a way of working, nothing to build | - | - |
| 4268A | **What is built first**: The small holes: the emoji panel (4270), night light (4273), printers (4277) and a window kept in sight (4264). Each one can be finished and checked by itself. | - | Decided; the order of work. The emoji panel is built (PR 626, 24 Dec 2026); night light is built (PR 622, 24 Dec 2026); printers are built (PR 629, 24 Dec 2026); a window kept in sight (4264A) is built (PR 632, 24 Dec 2026) | - | - |
| 4272A | **Speaking to the PC, and having text read aloud**: A Spoke of our own on that engine. Hold a key and speak, and the words land in the program in front. Mark a text and have it read aloud. Captions can come later. First a trial in the VM, which needs those downloads. | - | Not built | - | The trial in the VM, which needs the downloads |
| 4274A | **The administration tools**: One Spoke with a page for each tool (the page's own idea, not from a project). Services and Events first, then tasks, devices and the registry. A line in the menu changes over when its page is ready; until then it opens Microsoft's tool. The owner: "Note that we have already started on the Win+x menu." | - | Part built: Services and Events and the window around them are built in Spoke-Aedilis (PR 649, 25 Dec 2026; the row for it is in ["Built, still to try"](#built-still-to-try)). Tasks, Devices and the Registry: the three pages are merged in Spoke-Aedilis (pull requests 1 to 3, 25 Dec 2026 at 07:26 and 07:27) and in Roda's pin from the pull request that moved it to the Spoke's main; not read or run by the session that wrote this row; a second reader and a VM trial like the first two pages got are NOT done; their Win+X lines follow in a later pull request | Reading and trying the three pages (second reader, VM trial), then their Win+X lines | - |
| 4276A | **Screens: resolution, order and saved sets**: A window of our own. Drag the screens into place, set resolution, refresh rate, scale and HDR for each, and save it all as Desk, TV or Docked. A change goes back by itself after 15 seconds unless you keep it. | - | Not built | - | - |
| 4279A | **Swipes with three and four fingers on a touchpad**: Roda reads the fingers itself, and a swipe does a Roda thing directly: next desktop, Window list, show the desktop, status panel. You choose which swipe does what. The first step is to see what Windows' own swipes still do under Roda. | - | Not built | - | Seeing what Windows' own swipes still do under Roda |

On the page, "that engine" in 4272A is sherpa-onnx, "those four" in 4252A are Norwegian, German, French and Spanish, and the FreeRDP window in 4251A is 2107A (`docs/action-centre-handover.md`).

### Section 3ap: Roda as the shell fails gracefully (12 Dec 2026, cards 2810-2817)

Detail rows: [section 3ap](#3ap-decided-roda-as-the-shell-fails-gracefully-12-dec-2026-cards-2810-2854). The design and its evidence: `docs/shell-robustness.md`.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2817A | RodaPE gets the watchdog and safe mode, with Ianitor's tools as the last step | medium | Not built | The watchdog is compiled out of RodaPE (`Watchdog.cs:13`) | Work cards 2838, 2840, 2852; Ianitor |

### Section 3av and 3aw: CPU and RAM on the menu bar; Argus as a Spoke (16 Dec 2026, cards 3170-3185)

Detail rows: [section 3av](#3av-decided-cpu-and-ram-on-the-menu-bar-16-dec-2026-cards-3180-3185-all-answered), [section 3aw](#3aw-decided-not-built-argus-as-a-spoke-and-the-task-manager-candidates-16-dec-2026-cards-3170-3179-all-answered).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3183B | The CPU and RAM bars turn red when Vigil says usage stayed high | medium | Not built | Vigil has no usage check; the bars keep one colour. Since 4210 the bars are the Tasks button's icon | A usage check in Spoke-Vigil |
| 3170A-3179B | Argus as Spoke-Argus, cut down; task manager candidates Argus, CyberManager, Awam | large | Not built | Backburner on the owner's word, 16 Dec 2026 | The owner |

### Section 4: Later (decided "Later", not built; listed in short)

Detail rows: [section 4](#4-later-ask-again-when-this-list-is-planned).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 930, 1302 | Jump lists | - | Not built | Not found | "mockups first" (1624B) |
| 931 | Window previews on hover | - | Not built | Not found | Later (1623B) |
| 1766 | Sound effects on alerts | small | Not built | Not found for the panel | "Later" |
| 875, 880, 882, 884, 886, 893, 904, 905, 909, 910 | Mouse wheel on bar buttons; typo-tolerant matching; App Paths programs; Explorer's menu on Programs entries; Update and restart; media keys; window grid; saved layouts; RodaBar words in language tables; script-driven menu-bar items | - | Not built | Not found | "Later" |
| 914, 916, 917 | Unit converter; hold-Win shortcut card; Space for quick preview | - | Not built | Not found | "Later" |
| 1307 | Hot corners | - | Not built | Not found | "Later" |
| 1852 (tint) | Wallpaper tinted in a colour | - | Not built | Not found | "Later" |
| 1882B | Windows' accent colour as Roda's highlight | - | Not built | Read only (gap analysis) | "Later" |
| 1983A | AI agent working inside a machine | - | Not built | Not found | "After that window (step 2 of 1942A)" |
| 1971B | Sound device per feature desktop | - | Not built | Not found | "Until then, Windows' own setting" |
| 2158C | Local music and video player | - | Not built | Not found | "comes later, tried first with the Pluteus player" |
| (none) | Screen recording; sound recording | - | Not built | Not found | "Later" |
| (none) | SoMe room (named in 2530A) | - | Not built | SoMe is a window (3240A, `OpenSomeRoomCommand.cs`), not a room | "Ask again when this list is planned" |
| 2530A (part) | Code room: the AI room renamed and widened to programming tools | - | Built | The name Code is built (the posters PR, 11 Dec 2026); the programming tools are 4324A (25 Dec 2026) | A try of 4324A in the test VM |
| (none) | Roda's own task switcher | - | Not built | Not found | Asked for "later"; its details are settled when planned |
| (none) | Greyscale program icons | - | Part built | Built for the notification area's icons (`GreyIcon.cs`, setting `GreyTrayIcons`); not for programs' icons elsewhere | Its details are settled when planned |
| 2578A | Reaching this PC from a browser; game-grade streaming | - | Not built | Not found | "Ask again when this list is planned" |

Only ideas, not decided, so not counted above: RustDesk support, Roda on Linux.

### Section 6: Names

Detail rows: [section 6](#6-names-9-dec-2026-cards-2530-2545). Added on 11 Dec 2026: the list first stopped at section 4. Only the names people see count here; the names in the code stay until a quiet moment (2533A).

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2531A, 2532A | A room in a window; on a PC with one screen that comes first | medium | Not built | Not found | - |
| 2538A | Roda's own settings window is always "Roda settings", with the wheel icon | small | Part built | The name is built (11 Dec 2026); the wheel icon on the window was not checked | - |
| 2596A | The program panel as a launcher only: favourites, all programs A to Z with a search box, folders; open programs leave it | large | Not built | The panel still lists the open programs (`AppBarLines.cs`); only the Android room has an A to Z list | - |

### Status not checked

Rows whose status could not be settled from the code, with the reason.

| Card | What | Why not checked |
|---|---|---|
| Section 4 | Code review and .NET 10 for older parts | Roadmap itself says to "first check which parts are meant"; all projects already target net10.0 |
| 901 | Alt+F4 on the empty desktop opens Shut down every time; one box only | `Desktop.xaml.cs` has an `altF4Pressed` path that opens the shutdown box (inherited from Cairo). Whether it now fires every time, with one box, was not tested. The gap analysis (9 Dec) says Missing |
| 1857A | RodaPE draws its wallpaper on every screen | Gap analysis says wallpaper per screen "Has"; the RodaPE-only code path was not isolated |
| 2507A, 2514A, low storage, overheating | Vigil's ClamAV runner and PowerShell-to-C# port | Roadmap: "Still to build"; Vigil repository not searched |
| 1963B | Windows kept off a feature screen | A guard exists in `FeatureDesktopHost.Placing.cs` per the handover; its rules were not read card by card |
| 2003-2006 | New pictures for the tour taken from a running Roda | Pictures are not visible to a text search |
| 1855C, 1856B | Counted above as Not built on a "not found" basis; the roadmap gives no built marker either way | Listed here so the weak evidence is visible |
| 2653C, 2658A, 2659A | Changes inside Aesop Fenestra for the Android room (the F-Droid installer, the app's own name and icon in the window bar, name and icon read as JSON) | They live in Erlbon/aesop-fenestra, which is another repository and was not read |

### Added by the audit of 21 Dec 2026

Decided rows that were in the detailed sections but not in this table. Evidence is in the audit file.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 2706A | No Roda on-screen display for now; wait for the VM round to show whether Windows' own volume pop-up is missing | - | Not built (deliberately) | Nothing to build until the VM round | The logon-shell VM round |
| 3090A-3094A | Install programs button, boxes with tiers, rows, list, the Program updates window | - | Part built | The licences and stamps of the list are a first proposal for the owner to read (not checked) | The owner reading the list |
| 2698A | A limit for an idle Roda, checked with the wake-up counter before each release | - | Part built | An automated check against the limit (the counter and the written limits exist) | - |

## Built or settled, moved out of "Decided, not built"

Moved on 23 Dec 2026, so that the list above holds open work only. The rows are as they were, except where a state was out of date.

### Built, still to try

The code is there. What is left is a try in a running Roda, a release, or what the row names.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3870A, 3871A, 3872A, 3873A, 3875A, 3876A, 3877A | Android ADB user backup in the Phone room (`Screen · Apps · Backup`, 440 DIP): `IPhoneBackupProvider` seam, incremental/resumable `.part` copy reusing `scrcpy`'s `adb.exe`, dated NTFS hard-linked snapshots (exFAT/FAT32 mirror fallback), SHA-256 manifest + "Check backup", private folder in `C:\Roda\Backups\Phones\<phone>`, contacts/SMS/MMS/call history/app list with honest partial status, plain-English `summary.html` + upfront limits note, `UsbWatch` plug-in offer (> 7 days old), English + Norwegian strings | large | Slices 1–3 built; Android 16 ADB engine verified on real phone (20 Dec 2026) | Smoke-tested end-to-end on real Android 16 (SDK 36): storage (`find`/`stat` + pull), contacts `.vcf`/CSV, SMS/MMS HTML/CSV, call history CSV, installed app list CSV (`scrcpy --list-apps`), NTFS hard-linked incremental Run 2 (`0` re-copied, `16/16` linked), SHA-256 `VerifyAsync` (`22/22` OK, `16/16` OK), `summary.html`. Still to check: visual check in live Roda UI, `DCIM`/multi-GB run, and OEM-blocked providers (e.g. Samsung) | Visual check in live Roda UI |
| 1860C | "Keep Roda as your shell?" at the first sign-in with Roda as the shell. The watchdog asks, in Windows' own controls, so a Roda that is black or silent cannot hide the question; the seconds left stand on a line of their own. No answer within a minute, "Go back to Explorer", a Roda that cannot stay up meanwhile, or a question that cannot be shown: Explorer starts now and is the shell from the next sign-in. The setting changes only when Explorer is there; when Explorer does not come, Roda starts again. How to get Roda back stands in Windows' notification centre, and in Roda's status panel when Roda is opened beside Explorer, until that alert is closed. Somebody who had Roda as the shell before this version is not asked | small | Built 25 Dec 2026 | Tried in a virtual machine on 25 Dec 2026 with Roda as the shell, Explorer blocked and Roda crashed or suspended meanwhile: every time a desktop came. Not tried: two screens, sleep, remote desktop. Windows itself removes old notifications | A release |
| 3323A-3327C | The CSV slice: short table names, three-part window, grid that fetches as you scroll, export to CSV and .xlsx, the separator rule | medium | Built in Spoke-Quaero | A look at the window by eye; a Spoke-Quaero release with the decimal rule (v0.1.0 has not) | - |
| 3328A, 3329A, 3350A-3356A | MSSQL and ODBC (Netezza, Oracle through ODBC): the Servers list, the connection dialog, a server's rows copied into DuckDB, Keep as table, read-only, cancel and the low-memory stop, the table list | large | Built in Spoke-Quaero (PR 2, merged 17 Dec 2026), released as Spoke-Quaero v0.1.2 (17 Dec 2026) | Netezza and Oracle not tried (no driver on the build PC); a domain-joined server not tried; the windows not looked at by eye; whether Roda's Spokes page picks up v0.1.2 without a new Roda release: not checked | - |
| 3328A (the "then" part), 3360A-3369B | Snowflake and Databricks (through their ODBC drivers), .xlsx in (one table per sheet), Microsoft Entra ID sign-in for SQL Server, Roda's look on the windows (slice 3) | large | Built in Spoke-Quaero (PR 4, merged 17 Dec 2026), released as Spoke-Quaero v0.1.3 (17 Dec 2026, zip and SHA256SUMS, hash checked by downloading back) | No Snowflake, Databricks or Azure account on the build PC, so none of the three was tried; the dialog not looked at by eye; Databricks' 2.x driver and `EnableTokenCache=0` not checked; whether Roda's Spokes page picks up v0.1.3 without a new Roda release: not checked | - |
| (chat) | The Machines menu becomes a panel in the Programs menu's form: boxes in columns, search, Groups / A to Z, one Add button, Edit, a band of running machines on top, tags on the lines | large | Built, slices 1 to 4 | Built in slice 1: `MachinesPanel.cs` in `MachinesMenu.cs`, search, Groups / A to Z, one Add button (the providers of 2931A came in slice 2: New machine, Add a remote desktop, Add an SSH computer), the band, columns of boxes. Built in slice 3: boxes fold to their heading and count (a click on the heading; remembered). Built in slice 4 (2970B-2973A): the Edit button and mode (name, tags, pin, remove from the list in a small editor under the line). Not run live. No dragging or ordering, by his decision (2973A) | - |
| (chat) | The boxes: Virtual machines (every engine, told apart by a mark), Containers (WSL 1 with them, 2928A), Outgoing connections (RDP, VNC, ICA, SSH, databases), Incoming connections, Tailscale, Tools (2929D); File transfer later (2922B) | large | Built | Built in slice 1: Virtual machines (Hyper-V, QEMU, Windows Sandbox and every WSL distribution, one list with a mark), Outgoing connections (RDP and SSH marks), Incoming connections (Windows' Remote Desktop and a running machine's SPICE port, read only), Tools. Built in slice 3: Containers (WSL 1, read from the registry's WSL version, 2928A) and the Tailscale box (peers from `tailscale status --json`, shown only when Tailscale is installed, running and signed in). VNC and Quadrum computers (added by the Quadrum work) now carry a mark. Built in slice 4: database lines (SQL Server, PostgreSQL; 2976A, 2977A) in Outgoing connections and the File transfer box (FTP, FTPS, SFTP, WebDAV, SMB; 2981A). Built after slice 4, on branch `claude/machines-panel-ica`: Citrix (ICA) lines (2935D). Missing: nothing of the boxes | - |
| (chat) | Colour for the boxes chosen in a settings window, from a fixed set tuned for readability, in the Machines panel and the Programs menu alike | medium | Built, slices 4 and after (branch `claude/programs-box-colours` for the Programs menu) | Built in slice 4 (2979B, 2980A): the Machines panel's boxes take their colour from a "Box colours" group in the Settings window's Menu Bar tab (eight choices, light and dark, stored by box name in machines.json). Built after slice 4 (2979B, branch `claude/programs-box-colours`): one colour for all of the Programs menu's category boxes, a "Programs menu" row in the same Settings group, read from the same key ("Programs") in machines.json; Default keeps the theme's own ground. Not run live. The Settings menu (section 3ar, 3086A) has one row of its own, key "SettingsMenu", read the same way, on branch `claude/settings-menu-blocks-07de59`. Missing: a colour per category, if wanted | - |
| (rule: never ship broken, handled in code) | The suggestion line no longer contradicts the graph's count, and a 2.4 GHz shape on channel 1, 13 or 14 is drawn whole | small | Built, in main (PR 234) | Checked only drawn off screen | - |
| 935 (with 1303, 1304, 1926B) | Sign for microphone, camera (and location, screen capture) in use; battery of wireless mice and headsets | medium | Signs built | Built 23 Dec 2026: the microphone, camera, location and screen capture signs on the menu bar (red, pulsing, names the program; 4200B recording red, 4201B thin line only). Not tried in a running Roda. The battery part is 1304, still in the list | Nothing written |
| 1303 | Mic and camera sign from Windows' privacy records | small | Built, not tried | `PrivacyUse.cs`, `InUseSign.cs`; the audio-session second check for the microphone is not built | - |
| 1926B | In-use sign covers microphone, camera, location, screen capture | small | Built, not tried | `InUseSign.cs`; screen capture only where Windows records it, and Settings says so | - |
| 1306 (part) | Link to Windows' own notification settings | small | Built | "Windows' notification settings" on Roda settings' Status panel page (`SettingsWindowsToastsPanel.cs`), not at the do-not-disturb switch; no try recorded | - |
| 2563A-2566A | Screens per computer; Windows keys only when full screen; quiet reconnect; certificate trust | small to medium | Built | Multi-screen picker drawing (`2563A`, `.rdp` `use multimon`/`selectedmonitors` + `Quadrum.exe` span & `OnDpiChanged` DPI tracking), fullscreen `Ctrl+Alt+Home` / top borderline reveal (`2564A`), 2-min quiet reconnect over dimmed last picture (`2565A`, `2915A`), and first-time + red changed-certificate trust dialog & NLA (`2566A`) built across Roda & `Spoke-Quadrum` (13 Dec 2026) | Roda's own remote desktop window (1950A) |
| 3010B (Code room) | The window has a header (name, tool and model, when it ran and for how long) and the prompt folded under it, then the answer | small | Built 13 Dec 2026 | Not seen in a running Roda | - |
| 1863B | First VM round on the logon basics | - | Done | Rounds run on 13, 18, 19 and 22 Dec 2026 (`shell-gap-analysis.md`): signing in, the ways back, start-up programs, virtual desktops and Windows' Settings. Left: the wallpaper on each screen, Shift at sign-in with a real keyboard | A VM with two screens; a real PC |
| 2514A | The Startup doctor starts from Vigil (the owner, 16 Dec 2026: a gap to fix) | large | Built (16 Dec 2026) | Spoke-Vigil PRs 3, 4, 5: Run keys, startup folders, Winlogon, IFEO, AppInit, services and drivers, scheduled tasks, browsers and their policies, the proxy and the hosts file; read only, `vigil startup`. Not yet: a broken signature reads as "not signed"; the task reader has not run on real task files (needs administrator rights); not compared entry by entry with the PowerShell doctor; Roda's Startup list window shows it and turns entries off (3220A-3226A) | - |
| 876 | Show desktop per screen | - | Built | Right-click on the Show desktop button, and the desktop menu (PR 512); no try recorded | - |
| 899 | Windows' power mode on the power plan item | small | Built 23 Dec 2026 | The owner, 23 Dec 2026: "why do I not have power settings in my version of Roda?", then "Add power mode too". The item was hidden on a PC with a single plan, and Keep awake and the plan editor with it. It now always shows, and with a single plan the dial steps through Windows' power mode, for the power source in use (`PowerPlans.cs`, `PowerPlanMenu.cs`). Tried in the VM, which has a single plan (23 Dec, 18:52): the item on the rail, a step clicked, a change from outside, the tooltip, Edit plans. On a laptop with one plan, plugged in, all three steps with the flyout drawn off screen. Not tried on battery or with energy saver on. A pick closes the flyout | - |
| (chat) | Containers box: one line per project with a status light, no containers in the band on top, "off for ..." on stopped ones, a click opens the web page and never starts a stopped one, one alert when the container program goes down | small | Built 23 Dec 2026, not yet used in a running Roda | See 3r, 23 Dec 2026 | - |
| (chat) | Machines menu regrouped: no cards on top, one Other computers box with the connected ones first, one bar at the bottom for each service someone uses on this PC, Tools as a button | medium | Built 23 Dec 2026, not yet used in a running Roda | See 3r, 23 Dec 2026 | - |
| 4270A | **An emoji panel on Win + full stop**: The panel, with Noto Emoji's line version in its thinnest weight, in one colour that follows the theme. One font file, 0.9 MB for that weight, licence OFL. Not the coloured set. The owner: "I'd ideally see a thin line version of the emojis. I like neither of the alternatives", then, shown two line sets, "4240A". Built as `EmojiPanelWindow` (`src/Roda.MenuBarExtensions/Emoji`): under the text cursor of the program in front when it shows one, else in the middle of the screen. A search box finds an emoji by its Norwegian or English name or search word (`kaffe` and `coffee` both give the cup; the names are Emojibase's, MIT), a Recent tab and nine group tabs, the mouse or the arrow keys with Enter; Esc clears the search and then closes, and a click outside closes. The pick is typed into the program in front with Unicode keyboard input, not through the clipboard, so that program draws it its own way. 1917 emoji from `NotoEmoji-Light.ttf`; WPF's text draws this font's emoji above U+FFFF as empty boxes, so `EmojiGlyphs` draws them from the font's own glyphs. Desktop build only | medium | Built 24 Dec 2026 | Left out: GIFs, kaomoji, stickers, a skin tone picker (the skin-tone variants are not listed) and six joined emoji the font has no picture for (a woman and a man walking, kneeling and running "facing right"). Tried in the test VM with Roda as the shell, in Notepad and in Windows Terminal's cmd: the key, search in Norwegian and English, a pick with Enter, with a mouse click and with the arrow keys, a pair above U+FFFF, a joined emoji and a flag, Esc, a click outside, Tab; the first open took 320 ms. The panel was also drawn off screen in light and dark. Not tried: the owner's own screens (several screens, scaling), a program running as administrator (Windows blocks typed input into it from a program that is not elevated), programs that ignore Unicode keyboard input. Windows Terminal's edit line shows an emoji above U+FFFF as two replacement marks until Enter, but the emoji arrives whole (an `echo` prints it) | The owner's try on his own screens |
| 4280 | **The switches in the menu flyouts, from the keyboard**: Space and Enter flip Night light, Keep awake, Bluetooth, Airplane mode and the mouse wheel's switch as often as they are pressed, and the flyout stays open. Tab passed Night light and Keep awake by; on the other three the first Space worked and then ended the menu, and Enter did nothing (seen off screen). The two keys are taken before the CheckBox gets them (`IconFrame.InstallKeys`, for every menu). Night light, Keep awake and the wheel's switch now have a name for a screen reader. 4280B, the owner's choice among five drawn looks: a switch the keyboard is on has a button's square frame around it (`RodaSwitchFocus`), since one that is on is all accent colour; the switches in the clipboard window and "Edit plans…" have it too. The mouse works as before. Desktop build only | small | Built 24 Dec 2026 | Tried in the test VM with real keys and clicks on the real flyouts in a test window; the wheel's switch and the frame only off screen. Night light's and Keep awake's switches also in the running Roda there (PR 630). Not tried: a screen reader itself. The faults found next to it are fixed in 4281 | The owner's try |
| 4281 | **Four faults next to 4280** (the owner, 24 Dec 2026: "Fix all four"). (1) A screen reader's own toggle, and the + and - keys, now work what the switch is for: Bluetooth, Airplane mode, the mouse wheel, the clipboard window's switch and the alarms. Before, only the switch moved, since such a toggle raises no `Click`; showing a state that was read never works a radio. (2) Space and Enter on Night light's two "When" choices pick, and the keyboard stays. Before, Space picked and let the keyboard go, and Enter picked nothing and ended the menu. The flyouts' ordinary buttons let it go after Space too, and the same few lines cover them (in `IconFrame.InstallKeys` since PR 630, so that the buttons in Machines, Programs and the other menus have them as well). (3) After any number of clicks in a flyout Esc closes it; the place that takes a click is no larger. (4) The status panel's alarm switch has 4280B's frame, and the keyboard stays on an alarm's switch when the list is made again after a press. The switch sits 7 pixels further in, or the list's scroll area cuts the frame off. Desktop build only | small | Built 24 Dec 2026 | Measured on the real controls in a hidden window, before and after. Tried in the test VM with real keys and clicks on the real flyouts in a test window (Bluetooth, Network, Night light, Keep awake); the mouse wheel's switch, the clipboard window's and the alarms' only in the hidden window, and the alarm switch's frame drawn off screen in light and dark, on and off, at five scales. In the running Roda there (PR 630): Night light's two choices with Space and Enter, and Esc after a click. Not tried: a screen reader itself. The same fault in the rest of Roda: 4290 | The owner's try |
| 4290 | **The screen reader fault of 4281 in the rest of Roda** (the owner, 24 Dec 2026: "Fix all of Roda"). A screen reader's own toggle or choice moved the tick and nothing else happened, since the work hung on `Click`. Now it hangs on the tick itself, in more than 80 places: 47 in the Settings window, and in the Welcome window, the window bar (Show desktop, Window list, Switch), the tray's arrow and the list of all program icons, the app bar, the Programs menu's install bar, the Machines panel's Edit, the task manager's columns, the big clock's 24-hour dial, the screen grabber's menu, the feature desktops' page, menus and dialogs, Some's settings and the window for the history key. Opening a window or showing a state works nothing. A menu line with a tick still does its work after the menu has closed (`MenuTick.OnTick`). `ScreenReaderTests` reads the source and fails when something with a tick works on `Click`. The same code in RodaPE, whose alarm and Airplane mode switches no longer have a version of their own | medium | Built 24 Dec 2026 | Tried in the test VM on the running Roda, main and this one after the other: with a screen reader's command 39 of 61 ticks in Settings wrote nothing before, and all of them write now; the window list, Show desktop, the Machines panel's Edit and the task manager's columns do their work; clicks and Space as before. That round found one fault, fixed before the merge: opening the menu bar's settings card switched "A desktop for each screen" off. The same checks again on the build with the fix (24 and 25 Dec 2026): the menu bar's card now opens without a change in the settings file, the window list and Show desktop work by click, by Space and by a screen reader's command, and in Settings a screen reader's command writes all 61 ticks (22 on main) while a click and Space write 15 of 15 each, with all 17 pages and cards opened without a change in the file. Not tried: a screen reader itself, RodaPE beyond its build, what the Programs menu's install bar does to the list, the window bar's Switch button, the tray's arrow and the big clock's dial (none of the three showed in the VM), Some's settings and the feature desktops' own page. One difference for the mouse: a click on a choice that is already picked no longer writes it again; for the menu bar's edge that click also moved the window bar back to the other edge. Found and left: the slider under a chat video follows only the mouse and the left and right arrow keys, the music player's bar only the mouse; on the feature desktops' page and in Some's settings a tick draws the page again and the keyboard loses its place, as after Space before; in Settings a click on a half-ticked group of the info stamp hides all its rows, though the code's comment says it shows them | The owner's try |
| 4273A | Night light in the Brightness menu: a switch, a slider for how warm, a slider to dim further than the screen can by itself, and when: Roda's own evening and night (16 to 04, `DayCycle`) or hours set in the menu. Each screen's gamma ramp is set (`NightLightService`, `ScreenColours.cs`, rules in `NightLight.cs`); a screen in HDR or wide colour is left alone and named in the menu; the screen's normal colours come back when warm ends, when the switch goes off, when Roda ends (also by `Environment.Exit`), at the next start and from the watchdog, through a note in the data folder written before the first change. The Brightness item now shows on every PC (it used to hide when no screen took brightness over its cable) | medium | Built 24 Dec 2026 | The rules and every way out are tested with a fake screen; the real Windows calls (set, read back, restore after a killed process) and the menu's switch, sliders and choices (real mouse clicks on the real control in a test window) were tried in the test VM, whose virtual screen takes and gives back ramps but shows no colour change, so how it looks on a real screen was not seen; the HDR question was only asked of screens that are not in HDR. Windows takes a ramp only down to half of the plain one unless a machine-wide setting (`GdiICMGammaRange`, administrator rights) is changed, so the warmest is blue at half (about 3250 K) and the darkest is every colour at half; Roda stays inside that and does not change the setting. Windows' own night light is not detected: it adds to this one, and the menu says so with the link to its page | The owner's try on his own screens; his word on whether to offer the Windows setting for a wider range |
| 4264A | **Keep a window in sight**: One copy at a time. Keep in sight is a line in the window button's menu. You put the copy where you like and pull a corner to change its size. A click goes to the window, a cross closes the copy. Built as `KeepInSight` (`src/Roda.VirtualDesktops/KeepInSight.cs`) with the line after "Keep on top" in the window bar's menu; it reads "Stop keeping in sight" while the window is kept, and is left out for an Android app docked in the program panel. The copy is a small window above the others with the window's live picture (Windows' own window thumbnail, no capture of our own), its title and a cross; low and to the right on the pointer's screen at first. It takes no focus, is on no window bar, and is on every desktop. Drag it anywhere (it comes back inside the screens' work areas), pull any of its four corners (the window's proportions stay, 160 px wide at the least). A click is a press that moves less than Windows' drag distance: it goes to the window (to its desktop first, and a minimised window is restored). The copy follows when the window changes shape, takes the other window when another is kept (place and width stay) and closes when its window or Roda ends. A one-second timer runs only while a copy is open. Where the card is silent: no key, only the menu line; the picture is the window's own area (its title bar is the copy's title); place and size are not kept between starts. Desktop build only (RodaPE has none) | medium | Built 24 Dec 2026 | Tried in the test VM with Roda as the shell (one screen, 1024 x 768, 100%): the menu line in both texts; a window with moving content and an Edge window as the kept window (live, also with another window fully over it for 5 s); a click, a click that moves 2 px, a drag, a drag far off the screen, each of the four corners and the least width, the cross, another window kept, the window made wider and taller and back (the copy follows in about two seconds), hidden (the copy says "This window is hidden" and is live again when the window is shown), minimised (the picture stands still and the copy says "Minimised: its last picture"; a click restores the window), closed, on another desktop (the picture stays live, also when the window changes size, and the copy says "On another desktop"; a click goes to that desktop and the window), Roda ended with a copy open. The copy never took the focus. A click on the copy of a window on another desktop only gave the focus to the hidden window; found in the VM and fixed. A live picture of a minimised window is not there: Windows keeps the last picture. Live would need Roda to hide such a window with the shell's cloak instead of minimising it (a change to minimise and Show desktop for every window), or a capture of our own (whether Windows' capture gives frames for a minimised window was not checked); both are large. Not tried: several screens, other scaling, a screen unplugged with the copy on it, Win + D (it and Win + R, sent from the host, did nothing in the VM; by the code Show desktop minimises the windows the bars list, and the copy is on none), the Alt + Tab list itself (the copy is a tool window), protected video and full-screen games (they will probably show black), an Edge window on another desktop (a test form and a Windows Terminal window started by the VM's helper would not move to another desktop and Edge was not tried; only the Notepad there moved), a docked Android window, the owner's own PC | The owner's try on his own screens (several screens, scaling, a video behind a window); his word on whether a minimised window should stay live (see Missing) |
| 4282A, 4283A, 4284A, 4285A, 4286A, 4287A, 4288A | **The administration tools Spoke (card 4274A)**: all seven answered A on 24 Dec 2026, suggested answers accepted. 4282A: the name is **Aedilis**, the Roman official who kept a city's buildings, water, streets and markets in order; the repository is Spoke-Aedilis. 4283A: **public, now**: Erlbon/Spoke-Aedilis, Apache-2.0, pushed with what is built so far; nothing is released yet. 4284A: **one Windows question per change**: Windows' own programs do the work, started with rights for that one change; nothing of the Spoke's own ever runs with rights; the Security log is read the same way: one question, then the page shows the last 7 days from a copy of the log; Refresh asks again; a second reader checks the few lines that build the command before anything is merged. 4285A: **one window, a strip of pages at its left**: Services and Events, and under them Tasks, Devices and Registry, which open Windows' own tool until their page is built; a second click on a menu line comes to the same window, on that page. 4286A: **carried**: the setup holds a starting copy, so the two lines change over on every PC with Roda from the first day; the repository is public; a release can follow for updates through the Spokes page. 4287A: **what you use Services for in a day**: the list with name, what it does, state, startup type and who it runs as; search; All, Running and Stopped; Start, Stop and Restart; the startup type (Automatic, Automatic delayed, Manual, Disabled); the details strip; the question before a service others need is stopped; Windows' refusals in plain words; and the button for Windows' own Services. 4288A: **browse, find, copy, save**: the logs Application, Security, Setup and System and the other logs that have events (with a search); filters for level, time (the last 24 hours at first), source and words in the text; newest first; the full message and details of the event you pick; Copy; Save the shown events as .evtx, CSV or XML; open a saved .evtx. The Security log asks Windows for rights, then shows the last 7 days from a copy; Refresh asks again. Built in the public repository Spoke-Aedilis and carried by Roda as `aedilis.exe` beside `Roda.exe`; the Services and Event Viewer lines of the power tools menu start it on its page and pass Roda's settings file, and open Windows' own tool where the Spoke is not there | large | Built 25 Dec 2026; second reader and VM trial done 25 Dec 2026 (PR 649, merged 25 Dec 2026 at 03:16); the second reading missed a hole in the elevated scripts, found afterwards and fixed (see the erratum at the end of the next cell) | Tested without Windows' own question: the Spoke's 124 tests (made-up services and logs; the scripts run without rights against names that cannot exist; both pages drawn off screen in both looks and both languages) and Roda's build with the carried copy. Second reader and the trial (25 Dec): five fixes in the Spoke (two programs with different rights crashed the second one; a restart that stopped at Windows' 1056; a refusal in a chain blamed the wrong service; a saved log file that Windows refuses showed the rights button; a wrong count in a text); the limits it left are listed in PR 649. VM trial (25 Dec, Windows 11 build 26200; the VM's user is an administrator who answers Windows' question): command lines of 2000, 8000 and 32000 characters ran with rights and gave their exit number back; `aedilis.exe` as a real window; Start answered No and Yes, the startup type, Restart all with a disabled member, the Security log through the real question (the copy is readable and is deleted when the log is left), a second start coming to the same window, one window for each kind of rights, `--settings` (light look, Norwegian); the scripts' exit numbers against three test services (1056, 1058, 1060, 1068, 15007); `sc.exe config ... auto` clears the delayed-start flag. NOT done: a trial as a standard user who gives an administrator's name and password (a session does not type a password into Windows' own box; the credential path and the exit code through it are unseen). NOT tried: a physical PC; Windows 10; a screen reader and high contrast; what Defender, AppLocker or WDAC do to a hidden `powershell -Command`; Stop clicked in the window (run only as a script); the two Win+X lines clicked in Roda; Roda's setup carrying the file; `dotnet publish`; RodaPE. ERRATUM (25 Dec 2026): the second reading above did not find that the first command of every script with rights, `Add-Type`, was looked up through the PATH and the user's own module folders before PowerShell loaded its module, so a program a user had planted there ran when a test ran the script without rights; with rights it would run if the process gets the PATH of the user who asked, which is not checked. A second reader of another session found it at 03:31; Spoke-Aedilis pull request 4 (merged 25 Dec 2026) loads the assembly through .NET instead, and its two new tests (a planted `Add-Type.cmd`; the commands every script names) fail with the old line. Roda's pin held the old line from PR 649 until the pull request that moved it to the Spoke's main; nothing was released with it. NOT tried: the fixed scripts with rights in the VM; whether the process with rights gets the PATH of the user who asked, and whether a .NET profiler set in that user's own environment reaches it (no line in a script can stop that). NOT done, kept open: six small points from a fresh agent's reading of the Spoke at `9e55749` on 25 Dec 2026, all still true at `65ed24f`: (1) a saved log file that Windows refuses shows the program's own English sentence "The log ... needs administrator rights", also in the Norwegian window; (2) the README and `SingleInstance` say one window for each Windows session, but a program started with rights gets a window of its own; (3) `SingleInstance.Send` catches only a timeout and an I/O error, so an `UnauthorizedAccessException` from any other cause still stops the second program, as it did for the two kinds of rights before the fix; (4) both kinds of window share the folder `Spoke-Aedilis` in the temporary folder, and either one deletes every `.evtx` file there when it starts; (5) one text blames Windows for the Spoke's own limit of 2000 characters in a command line; (6) neither the restart loop nor the two window names has a test of its own. Asked whether to fix them now or bundle them with the pages update, the owner answered "Bundle them" (25 Dec 2026); the pages were pinned without them at 07:51 the same day (pull request 673), so they wait for the next Spoke update | The Win+X lines and the setup, tried in Roda itself; the fixed scripts tried with rights in the VM |
| 4277A | **Printers and what is printing**: A window of our own: the printers, which one is the default, and what waits in each queue, with Pause and Cancel. A printer that has run out of paper, or has a jam, says so here. Picture A of the card: the power tools menu opens it ("Printers"); the menu bar icon (B) was not chosen. Built as `PrintersWindow` (`src/Roda`) over one small layer, `IPrintSystem` (`src/Roda.ActionCentre/Printers`), so that tests and drawings use made-up printers. The real side, `SpoolerPrintSystem` (System.Printing), makes every call on a background thread, one call for each printer, so a slow printer holds back no other, and a row shows the wheel and the time after a second; the default printer is read and set with winspool, because System.Printing opens the printer to give it. The window has the default printer first, how each printer is in plain words (amber when it needs a look), the selected printer's documents with Pause / Continue and Cancel, Pause printing / Continue printing and Set as default for the printer, and "Add a printer", which opens Windows' own page. A refusal from Windows is told in plain words and no administrator rights are asked for; "Let Windows manage my default printer" is told when it is on and is never changed; a stopped print service is told in the window. The wheel-and-time component of the Free space window moved to `Roda.Common.Loading.WaitLine`. Desktop build only: the rescue build has no print service and leaves the window out | medium | Built 24 Dec 2026 (PR 629) | Tested with made-up printers (18 tests): the words for each printer and document state, Cancel and Pause going to the clicked document, the default moving to the top, a refusal, a stopped print service and its return, a printer that cannot be reached while the others still show, a slow printer holding back no other, a cancelled document not coming back from an older answer. The window was drawn off screen in light and dark, English and Norwegian (the list, out of paper, a jam, a slow printer, a refusal, no print service, no printers). Tried in the test VM on 24 Dec (Windows 11, one printer, Microsoft Print to PDF, a standard user, print service running; real printers are never touched on a PC of the owner, since some are on a network and would be contacted): the real layer through a small probe (the list of printers, an empty queue, the default printer read and set, a printer Windows does not know, and Windows refusing a standard user who pauses the printer; all on background threads, under a second a call), and the window itself in the real shell, opened from the power tools menu and clicked by a test helper: the printer, "the default", Ready, the note that Windows chooses the default by itself, "Nothing is waiting", Pause printing answered by the plain refusal in amber, Check again, Close. Not seen: any document in a queue (the VM's only printer asks for a file name before a job exists, and Windows' own list showed no job while it waited, so Pause, Continue and Cancel on documents are tried with made-up ones only), a real change of the default (one printer; only the call that sets it to itself ran), Pause printing as an administrator, a stopped print service (needs administrator rights), an empty tray, a jam, a printer on the network, the other setting for the default ("Let Windows manage my default printer" off, and its wording in Windows 11), and "Add a printer": it started Windows Settings, but no Settings window showed within two minutes in the slow VM, so the printers page is not confirmed. Windows' error codes were seen for access denied and an unknown printer only; the rest are from the documented Win32 codes | The owner's try with his own printers |
| 2179A | **The mark for timers**: filled while a timer or the stopwatch runs, hollow while something is paused and nothing runs. It is the dot on the Timers button, on the status panel's rail, or on the menu bar if the button was moved there. The button's tooltip says which of the two it is, and a screen reader says the same as the button's name | small | Built 25 Dec 2026 | A test covers running, paused beside one that runs, paused alone, going on, and nothing left. Both buttons were drawn off screen in Metal Light and Dark, English and Norwegian. Not seen in a running Roda, and not heard with Narrator | A look in a running Roda: start a timer, pause it, go on |
| 3094A | **The program's icon in the Program updates window**, the part of 3094A that was left. The icon is the one Windows' own list of installed programs names for the program. An entry that names none (most Windows installer packages) and a Store app get the icon from the Start menu. Otherwise the row has the plain program sign. The rows show at once and the icons follow, read on Roda's icon worker (`UpdateRows.IconOf`, `UpdateRows.LoadIconAsync`) | small | Built 25 Dec 2026 | A test covers where the icon is taken from. The window was drawn off screen in Metal Light and Dark, English and Norwegian, with made-up updates of programs on a real PC. Not tried: a running Roda with Capio's own list of waiting updates | A look at the window when updates are waiting: which programs still have the plain sign |
| 4258A | **Send to a place**: Only what Roda already knows: your Android phone, and your own machines on Tailscale. Nothing of ours has to be installed on the other side. The list shows who can be reached now. The names stand in the drop slot (4257A), under what is kept: the Phone room's phone, and the person's own machines on Tailscale. Let files go on a name, or choose files in the slot and click a name. Each name says connected, on Tailscale, or asleep or switched off, and is read again every 15 seconds while the slot is open. A line says where the file is, or why it was not sent. The phone gets it with `adb push` in Downloads, a folder too; a PC gets it with `tailscale file cp`, files only. | large | Built 25 Dec 2026 | Tests cover that a name taken on the phone gets a number and nothing is written over, how names with quotes, spaces, a leading dash and other letters reach the phone and Tailscale, that only machines with the same owner in Tailscale's own list count, that the first failure stops the rest, that a folder is refused before anything leaves, and that a cancelled send is never said to have arrived. No test runs adb or Tailscale. The list was drawn off screen with made-up devices in Metal Light and Dark, English and Norwegian. Nothing was sent to a real phone or PC, and no real drag was tried | A try with a real phone and two PCs on Tailscale: drop on a name, click a name, a name that is taken, a folder, a phone that is asleep, Cancel in the middle of a large file, the cable pulled out |
| 4312A | **The firewall: a rule somebody else made that blocks a program**: The switch may turn such a rule off, whoever made it. Roda names the rule and asks first, then Windows asks for administrator rights as at every change. Nothing is deleted. Switch the program off again, and the rule is back on. Several rules for one program are all named and go off together. A rule from a company policy, and a rule for every program, stay locked, and the line says why. Which rules Roda turned off stands in the registry under `SOFTWARE\Roda`, where only administrators can write. A rule that was changed or removed since is left alone; the switch then shuts the program with Roda's own rule | small | Built 25 Dec 2026 | Tested on made-up rules in a registry key of the tests' own, with the real script run without administrator rights and the firewall commands swapped: off and on again, two rules with one name, a rule that is gone or changed since, and a rule that changed between the question and the change. The window and the question were drawn off screen. Tried in the test VM with real rules on 25 Dec 2026: Cancel, No, Yes, off again, a rule renamed while Windows asked, and a rule in the PC's own policy. Not tried: a PC that a company manages, another maker's firewall, a screen reader | The owner's own try |
| 4278A | **What an uninstalled program leaves behind**: A button, Look for leftovers, when the uninstall is done. A list shows each folder and registry key, why it is thought to belong, and how sure that is. What you tick goes to a quarantine and can be put back. The button is in the message after an uninstall. It is there only when an uninstaller ended well and the program is gone. The search is `LeftoverSearch` with `LeftoverPlaces` (what may never be offered), the moving is `Quarantine`, all in Roda.AppGrabber. Only registry keys start ticked, and only the sure ones: a folder may hold the user's own files (4317A). A folder is renamed into `Quarantine` in the user's AppData, never copied; a key is written down in full first. The way back is Power tools, Quarantine, with Put back and Delete for good on each line. Delete for good asks once and cannot be undone; nothing goes by itself (4318A). What needs an administrator (most of Program Files and the PC's own part of the registry) and what is on another drive is shown and left. | medium | Built 25 Dec 2026 | Tests run in a temporary folder and under a registry key of their own: why each find is offered and how sure it is, what is never offered (Windows' and the user's own folders, what another program uses, links), that a folder and a key with every type of value come back as they were, that a folder in use stays, and that putting back writes over nothing new. The windows were drawn off screen in Metal Light and Dark, English and Norwegian. Tried in the test VM on 25 Dec with made-up programs: the button, the list, the quarantine, putting back after a restart, and Roda ended by force on the way. Keys directly under HKCU\Software were not taken there; that is fixed since, and worked there in a later try. Delete for good has tests: only its own line goes, read-only files too, links are not followed, a folder with an open file or a running program in it is left whole, and a deletion that stopped says so and can be finished. It and the new ticks were tried in the VM on 25 Dec; a program running from the folder and the white list behind the question were faults there, fixed since and not tried again. Not tried: a real uninstall of a real program other than one Store app, a real profile | A try with a real program: uninstall it from the Programs menu, look for leftovers, put them in quarantine, put one back, and start the program after installing it again |
| 4253A | **Put down, pick up**: Put down is a line in the desktop button's menu. You name the job. Roda first shows what will come back and what will not, then asks the programs to close. Later you pick the name in the same menu, and the windows come back. "Put down..." stands on the row of the desktop you are on, and the jobs stand below the desktops with Pick up (`DesktopMenu.cs`). The code is in `src/Roda.MenuBar/PutDown`: `WindowRules.cs` says what comes back, `JobRuns.cs` puts down and picks up, `Job.cs` keeps one file for each job in Roda's data folder, and only `PcWindows.cs` touches real windows. A folder in Explorer or Dossier comes back, and a file when the program was started with it, Office says it is open, or Windows noted it as opened, and the title names it too. Other programs open without their file. Browsers, terminals, editors with a terminal, virtual machines, copy programs and installers, Windows' own helpers, boxes, programs with administrator rights and programs with a window on another desktop are left open. Roda only asks a window to close. | large | Built 25 Dec 2026, in part | Tests run on made-up windows: the record is on disk and read back before the first window is asked, nothing is asked when it cannot be written, a window that stays open is not counted, the record goes only when everything is back, picking up again opens only the rest, a damaged record is shown, a browser is not written down. The window and the menu's rows were drawn off screen in Metal Light and Dark, English and Norwegian. Tried in the test VM 25 Dec: Notepad with Save, Don't save and Cancel, a terminal, administrator rights, two desktops, a restart, two pick-ups, a deleted file and a damaged record. In a second round Explorer with tabs and a broken-off pick-up worked, but a large copy was cut off, since Windows' copying window belonged to rundll32 and was asked to close. Fixed since: nothing is asked to close while that window is up. In a third round nothing was cut off: a copy, also in its first second, a move, a delete, unpacking and a file question; Notepad, Paint and a folder window closed and came back. Not tried: Office, VS Code, Store apps | To try: Dossier, Word and Excel with unsaved text, a Store app, a screen taken away. Left to build: browsers with their pages, terminals and editors with their folders |
| 4254A | **Open and Save boxes that know where you work**: A narrow strip from Roda stands beside the box with three folders: the one in Dossier, the last one from the Files menu, and the last one this program used. One click puts it in the box. You press Save yourself. The strip (`FolderStrip`, `src/Roda.MenuBar`) is there while the box is the window in front, right of it or else left of it. The folder is typed on the box's own name line (`FileBox.cs`) and the name that stood there is put back; nothing is loaded into the program. Where the folders come from is in `DialogFolders.cs`: Dossier's settings file, a setting the Files menu writes, and the list Windows keeps of the last folder per program. Boxes that ask for a folder, boxes with a look of their own and programs run as administrator get no strip. One switch turns it off for all programs (4313A, 25 Dec 2026): Settings, Menu Bar, "Folders beside Open and Save boxes", on from the start; off, Roda no longer watches for the boxes. | medium | Built 25 Dec 2026 | Tests cover the folder read from Dossier's settings file (a new and an older Dossier), the newest entry for a program in Windows' own list, that a folder is offered once and a gone one not at all, and the strip's place beside a box. One real Save box was tried on a desktop of its own that was not shown: it went to the folder, the typed name stayed, and a gone folder was refused. The strip was drawn off screen in Metal Light and Dark, English and Norwegian. Seen in the test VM on 25 December 2026: the strip beside Notepad's Save box at once, and beside its Open box only after returning to it, since that box gets its folder view after it comes to the front. Fixed the same day: a dialog in front is looked at again for up to five seconds (a test with a made-up box). Not seen: an Open box after the fix, Save after a change of folder | A try in the test VM: an Open box after the fix, Save and Open boxes of several programs, a click on each line and then Save, a folder with no way in, a box closed midway, a program run as administrator. Dossier's own small change, so its folder is the one it is in now, is in Dossier's main since 25 Dec 2026 (Erlbon/dossier#20) and waits for a Dossier release |
| 4275B | **The firewall**: A page of our own over the firewall Windows has. One line per program in plain words, with a switch for going online and one for being reached from outside. Nothing pops up. It sits in the Spoke from 4274, or by itself. It is a window of its own (`FirewallWindow`), opened from the Power tools menu, Firewall. A switch works by one rule of Roda's own in the group "Roda programs" (`ProgramFirewall.cs`). Of other rules it changes only what 4312A says. The list is the Start menu's programs and the programs a rule names; Store apps and services are left out. When someone else's rule blocks a program, the line names it (4312A). | medium | Built 25 Dec 2026 | Tests run on made-up rules: what a switch shows, that off and on again leaves the program's own rules as they were, which rule a switch makes, and one line per program. The script for the change was run without administrator rights, with the firewall commands swapped for ones that only write down what they get. The real rules were read as an ordinary user. The window was drawn off screen in Metal Light and Dark, English and Norwegian. Not tried: a change of a real rule, Windows' own question, a company policy, another maker's firewall | A try in the test VM: stop a browser and let it out again, let a small server in, answer No once, and look at the rules in Windows' own window |
| 4265A | **Buttons in the window preview**: Previous, play or pause, and next stand under the picture when the program plays music or video. They go through Windows' own media controls, so nothing is done to the program. Under the live picture of 3260A (`DesktopPreview.cs`), with the media desktop's reader, now `src/Roda.Common/MediaSessions.cs`, which runs only while the pointer is on the window bar or the picture. A window's player is found by the window's own app id or its program's file name, the one playing before the one paused, so every window of a browser that plays shows the buttons. A button the player does not offer is dimmed. With the buttons on it, the picture stays 0.3 s after the pointer leaves the window's button, so it can be reached. Desktop build only: RodaPE has no pictures. | small | Built 25 Dec 2026 | Next, pause, play and previous were tried on a real player on Windows 11; the box was drawn off screen in light and dark. Not seen in a running Roda: the way from the button to the picture, and that a click there leaves the program in front alone. Not tried: real programs (a browser, VLC, Spotify), several players at once, a bar at the top, other scaling | A try in a running Roda |
| 4255A | **Where was I**: Files and folders only, from the list Windows already keeps of what you opened. A button on the Recent box opens it, day by day, with a search line, Open and Show in folder. Nothing new is written down about you. Built as `WhereWasIWindow` (`src/Roda.MenuBar`) over `OpenedList` (`src/Roda.Common`), which reads the shortcuts in the user's Recent folder and never writes there. The button is the last line of the Recent box, which now also stands while there is nothing recent in it. A line has Open and Show in folder while it is chosen or under the pointer; a double-click and Enter open it too. A file that is gone, or on a drive that is away, is told when it is opened. Desktop build only. | small | Built 25 Dec 2026 | Tested with real shortcuts in a folder of the test's own: the order, a file once, a folder told from a file, a file that is gone, the search, and the shortcuts left as they were. Read on a real Windows 11 PC: 328 shortcuts gave 167 files and folders, the oldest from September 2025, in 4.7 s the first time and 0.3 s the next; the 151 with no file are web addresses, pages of Windows' Settings and the like. The window was drawn off screen in light and dark. Not seen in a running Roda: the button in the menu, Open, Show in folder and the keys. Not known: how much Windows writes into the list when Roda is the shell. That a shortcut's own date is when the thing was last opened is how Windows is known to work, not measured here | A try in a running Roda |
| 4267A | **Where the map lives**: A page in Roda's repository, gone through at every release. The repository is public, so others can read it and suggest projects. `docs/open-code-map.md`: 213 parts in 15 areas, what Roda has, what still runs on closed code, the best open code found, and 69 open projects worth a look, with how to suggest one. The README and `docs/DEVELOPING.md` point to it, and the second says to go through it at every release. | small | Built 25 Dec 2026 | The states and numbers were counted by script. The parts changed by the merges from b34772b8 to b32aa492 were corrected by hand from `ROADMAP.md`, the source and the merge texts; the other lines were not read again | A check at every release |
| 4262A | **One waiting list**: A section at the top of the status panel, Waiting for you. Each line says who asks and what it would do, with Allow, Deny or Open. An amber number on the bell counts them. The section (`PanelWindow.Waiting.cs`) shows while something waits: jobs that need Allow (`WaitingJobs.cs`, read every 10 seconds and at once when Roda changes the queue, with or without a Code room open), Ego's question, and AI sessions that wait, which no longer stand among the alerts. Allow for Ego means once; Open brings its window forward with all four answers, and that window still comes by itself. The owner kept the window that opens by itself (4310K, 25 Dec 2026). The window is no longer modal, so the list can be clicked, and an answer in either place ends both. An AI session has Open and Dismiss. The bell keeps its number of alerts under it and gets the number of questions on a plate in the theme's amber. | medium | Built 25 Dec 2026 | Tested: the oldest question stands first, "Dismiss all" leaves the questions, an answer is given once, only jobs that need Allow are listed, and every place that shows the queue is told. The section and the bell were drawn off screen in Metal Light and Dark, English and Norwegian. Not seen in a running Roda: a real job, a real question from Spoke-Ego answered from the list, an AI session that waits | A try in a running Roda |
| 4260A | **Shape a room by hand**: A fourth layout for rooms, By hand. You start a program, the pointer becomes a cross, and you draw a rectangle. The program opens there, and the other windows stay where they are. Esc lets Roda choose, as today. `HandPlaces.cs` keeps the places and `DrawPlaceWindow.cs` lets you draw. The room dims, a line says which program it is about, and "Let Roda choose" beside it does what Esc does: the window fills the room. It comes when a program is started from the room itself (its page, the Media menu, "Add a page"). A program started another way is placed by Roda. What is in the room when By hand is chosen stays where it is. A drawn place lasts until its window is closed. | medium | Built 25 Dec 2026 | Tested: a new window takes the drawn place, the others stay, Esc gives it the whole room, a drawn place does not wait for more than a minute, and places are kept inside a smaller screen. In a test VM, 25 Dec 2026, Windows Media Player opened in the place drawn for it in a media room, and came back to it after the room's screen had been away | A release. A new place for a program that is already open is 4311A |
| 4311A | **Draw a place again in a room shaped by hand**: Right-click a program on the room's bar and choose "Draw its place again". The room dims as it does for a new program, with the words "Draw where Firefox goes" and the button "Let it stay". Draw, and that window moves there at once and comes to the front. Esc leaves it where it was. The line shows only in a room whose layout is By hand, and not for a game, since the layouts never place a game. A program that is minimised or on another screen comes to the place that was drawn. | small | Built 25 Dec 2026 | Tested: a window drawn again takes the new place and the others keep theirs. Tried in memory with a made-up program: the line shows only while the layout is By hand. In the test VM, 25 Dec 2026, the line, the drawing, the program that moves and comes to the front, and Esc that leaves it | A release |
| 4259A | **The Do box**: We write a short list for each part, beside its description. Centre Search shows the jobs that match under a heading, Do. Jobs of parts you do not have show as well, with a button to add the part. The list is `jobs` in `spokes.json`, beside `about`: ten jobs of seven parts, each started by a command of Roda's or by the part's own program with its options (`JobStarter.cs`, `SpokeJobs.cs`). At most four show, above the programs, found by the job's words, some more words in English and Norwegian, or the part's name. A part that is not on this PC says so, and its Add button opens the Spokes page at it; nothing is fetched before Add there. The search box on the menu bar does not show them. Only what can be started straight into the job is listed; other parts need that first. | medium | Built 25 Dec 2026 | A test checks that every job in the list names something that can be started and has Norwegian, and tests cover what typed words find. The rows were drawn off screen in Metal Light and Dark, English and Norwegian. Not seen in a running Roda: a job started from the search, the Add button opening the Spokes page, a screen grab started from it | A try in a running Roda |
| 4257A | **The drop edge**: One slot at the right edge, the same for the whole PC. It takes files, text and links from any program, and keeps them until you drag them out or press Clear. An icon on the rail opens it again. A drag held over the status panel opens the slot beside the rail (`DropSlotWindow`); let go on the rail, the open panel or the slot. It stays open until it is closed, cleared or empty, so there is time to find the place to drag to. The icon shows on the rail, above the bell, while something is kept. Files chosen together go out together, text and links one at a time, and what a program has taken leaves the slot. A file that is gone is struck out, with the folder it was in. `DropSlot.cs` keeps paths, text and addresses in `drop-slot.dat`, locked to the user's Windows account. Pictures and mail attachments that are not files yet are refused. | medium | Built 25 Dec 2026 | Tests cover what is kept (over a restart, unreadable on disk, cleared), that what is dragged out reads as what was dropped in, that a bar icon is left to the rail, and that the program dragged from is never told to delete its own. A small test program gave the same kind of file data to Explorer's own folder target: it moved or copied the file at once and said so. The slot was drawn off screen in Metal Light and Dark, English and Norwegian. In a test VM, 25 Dec 2026, a shortcut was dragged from Explorer's desktop into the slot and out again into a folder on another screen. The slot had opened 2 pixels wide, and closed before a drag from the rail could reach it; both fixed | A try in the test VM: dragging in from a browser and a text program, text, links and several files; the rail on the left; moving bar icons as before |
| 4261A | **Show me where**: You type 'sound' in Centre Search and pick Show me how. The screen dims, a ring marks the real button, and a card says what to click, with Back, Next and Stop. We write five first, such as sound, Wi-Fi and a screenshot. The five are sound, Wi-Fi, a screenshot, turning the PC off, and starting a program (`Guide.cs`). The ring finds its button by name in Roda's own windows (`GuideOverlay.cs`), so it follows a button that was moved to another bar; for one that is hidden or switched off the card says so and nothing is dimmed. When the click has opened the menu, the guide goes on by itself. | medium | Built 25 Dec 2026 | Tests cover each guide against the code (the button's name, and the words the step quotes, in English and Norwegian), what is typed, the steps as a menu opens and closes, the card's place on a screen left of the main one, and the ring round a real button in a window that is never shown. The card, the dimmed screen and the search rows were drawn off screen in Metal Light and Dark, English and Norwegian. Not seen in a running Roda: a whole guide | A try in the test VM: all five guides to the end, the clicks through the dimmed screen, Stop while a menu is open, the screen grab without the guide in it, two screens of different scale |
| 4271B | **A keyboard on the screen**: The one that is there. A button in the Keyboard layout menu starts Windows' older keyboard, or LiberNT's open one, which is made for a mouse. Little to build. The look is theirs, and Windows' one must first be seen to open under Roda. A button at the foot of the Keyboard layout menu, "Keyboard on the screen", starts `osk.exe` from Windows' System32 folder through the shell, because Windows starts a program that may type into every window no other way. ReactOS puts its own keyboard there under the same name, so on LiberNT the same button should start that one. The button is left out where the file is not there. | small | Built 25 Dec 2026 | Built and the text tests pass. In the test VM Windows' older keyboard opened, typed and closed under Roda, 25 Dec. Not seen running: the button in the menu | A try of the button in the next build |
| 4319C | **Where you reach a USB stick and your other drives**: A Drives box in the Files menu, one line for each drive and partition with a letter: name, how full it is, and Take out for a stick. And a stick button on the menu bar that comes when you put a stick in and goes when you take it out, with Open and Take it out | medium | Decided 25 Dec 2026, not built | All of it | - |
| 4320A | **"Most used" in the Programs menu** (878): a second row of icons in the strip on top, under your own, with the small heading Most used; up to six, most used first, without what is in the strip already. The owner's note: the two groups flow onto the same line when they are small enough to fit on it | small | Decided 25 Dec 2026, not built | All of it | - |
| 4321A | **Win+Tab as the shell: an overview of your windows and desktops** (484): the desktops in a row on top, this desktop's windows as large live pictures below. Click a window to go to it, or drag it up to another desktop. Beside Explorer Windows' own stays. The owner's note: use the window preview Roda has already (`DesktopPreview.cs`) | large | Decided 25 Dec 2026, not built | All of it | - |
| 4322A | **Which program icons start in a room** (3700A): Roda starts with a list. Games: Steam, Epic, GOG. Media: AIMP, Spotify. Code: Claude, ChatGPT, Copilot, Gemini, Ollama, Cursor. All others stay in the main tray. Any of them can be changed in the tray list | small | Decided 25 Dec 2026, not built | All of it | - |
| 4323A | **The screen while Roda starts as the shell** (1864A): a full screen in the theme's colour with the wheel and the name; the wheel that fills up takes the place of the progress line. The other screens get the same colour with nothing on them. It goes after 20 seconds at the latest | small | Decided 25 Dec 2026, not built | All of it | - |
| 4324A | **The Code room's programming tools** (2530A): editors and git programs. Visual Studio Code, Cursor, Antigravity, Visual Studio, Git GUI, the JetBrains programs, Zed, GitHub Desktop. No terminals but those an AI tool runs in, and no SQL programs. Each is a client profile in `AiClients`, the one list the AI programs are on too, so 2151A holds for them: while a Code room is open, such a program opens on that room's screen. The room's page shows the installed ones. A window of Git GUI belongs to `wish.exe`, which runs any Tcl program, so there the name of the script decides (`Native.TclScript`). Nothing is sent to a programming tool, and it is not on the AI page of Settings | small | Built 25 Dec 2026 | Tested: which files are known and which are not (VSCodium, Code - OSS, Windsurf, gitk, Git Bash, DataGrip), and the script on a Tcl program's command line. The room's page was drawn off screen with the programs found on one PC. Not seen in a running Roda | A try in the test VM |
| 4325A | **Icons in the Power tools menu**: one on every line, drawn in the same thin lines as in the Roda menu. The owner sees all of them in one picture before they go in | medium | Decided 25 Dec 2026, not built | All of it | The owner's look at the picture |
| 4326K | **Windows' own banners while the status panel is open** (2361A, first half): kept as it is, with the tick in Settings (3271C), off from the start | - | Decided 25 Dec 2026, nothing to build | - | - |

Desktops, the task manager and the Tasks menu:

| Cards | What | Status |
|---|---|---|
| 3930A, 3932D, 3934C, tooltip | The desktop list tidied: the other screen's shown desktop is marked "shown there" instead of greyed, the screen you are on is named; rename and close are a pencil and a cross on each desktop's row (shown on hover; the three text rows are gone); the picture beside the list goes on the right when the left has no room, and Windows' desktops get one at the PC too; the window title no longer lies over the open list | Built, not run on a screen (tests of the picture's place and of closing a desktop that is not shown only) |
| 3931 | Where the tick "A desktop for each screen" and the room choices go | The owner, 21 Dec 2026: the room choice is a small button on each screen's header line, shown on hover like the pencil and the cross, opening the room choices the bottom "Screens and rooms" list held, which goes; the tick is a Roda settings option. **Built, not run on a screen**: the room button is in the same right-hand column as the other buttons and opens the choices at the pointer, "A desktop for each screen" is a tick in Settings > Menu bar items, and the menu no longer has it. With the tick off the screens still get their lines under the list. Also the owner, 21 Dec 2026: under a screen's line only the desktop it displays is a row; the physical screens are listed first, then the other desktops inline under a "Virtual Desktops" line (Windows' own, so a second desktop does not look like it is on screen 1) and a "Screen N - Virtual Desktops" line for each other screen; the plus and the room glyph (not on the main screen, 2165A) are on those Virtual Desktops lines, and the plus replaces the "New desktop" row, which stays only with one list for all screens. Each screen line has a Show desktop button for that screen (hover; always visible as "Restore desktop" while that screen's windows are hidden); the Show desktop line next to Task View stays |
| 3935 | How a new user finds the program panel | The owner, 21 Dec 2026, answer A: a handle on the left borderline, a thin amber tab about 8 by 36 px in the middle of the strip, always there. A click on it opens the panel; the strip still opens it on hover. **Built** 21 Dec 2026 (PR 524, `EdgeStrip.ShowHandle`); no try on a screen is recorded |
| 3960A-3968A | The task manager window (section 3bc) | The owner, 21 Dec 2026: 3960A a window of its own from the Tasks menu's button and Ctrl+Shift+Esc, the menu stays the glance; 3961A one list, tree by default, Tree / Flat switch; 3962A (PID added 23 Dec 2026, 3962D) columns Name, PID, CPU, Memory, Disk, Running for, the rest on the header's right-click, sorted by CPU; 3963A two buttons End task (gentle) and End now (force), "End the whole tree" on right-click; 3964A a question only for system tasks, other users' tasks and Roda itself, core Windows tasks cannot be ended; 3965A "Try as administrator" per task; 3966C an Admin prompt button and Run new task with an "as administrator" tick; 3967A PowerShell 7 if installed, else 5.1, no cmd; 3968A the Windows Task Manager button stays in the menu. **Decided; the menu, the window, ending, guards, administrator retry and prompt built 21 Dec 2026, in main (PR 529); the window was redrawn in PR 580 and tried in a VM on 23 Dec; the columns path, user and publisher (3962A) built 25 Dec, not tried in a running Roda. Not run on LiberNT** |
| 4210-4212 | One home for the load and the busiest programs (section 3bc) | The owner, 23 Dec 2026: 4210 only the Tasks menu remains, the CPU and RAM item (3180A-3182A) goes; its button's icon is three live bars (CPU, memory, disk); 4211 the menu lists the busiest programs by disk too; 4212 the left side's menus can be reordered by dragging in the Arrange window, as a change of its own afterwards. 4213-4215 the Tasks window in Roda's own look, the last five minutes of the chosen task, and groups with totals; 4216 groups of one's own. **4210, 4211 and 4213-4216 merged as #580 on 23 Dec 2026 and tried in a Hyper-V VM, not released; 4212 merged as #583 on 23 Dec 2026 and tried in a Hyper-V VM, not released** |

### Cards 3940-3949: SoMe's screens for WhatsApp (21 Dec 2026)

Page "Roda: SoMe and WhatsApp" (https://claude.ai/artifact/WjC5TVMSYmJtHLUKJWHcdY), answered 21 Dec 2026. WhatsApp only: no such button on a tab whose service cannot do it. The engine part (Spoke-Garrio roadmap stage 6) is tested against a stand-in only, not with WhatsApp. Desktop build only. All ten are built (21 Dec 2026), checked with made-up events and a drawing of the window off screen; not tried in a running Roda or with an engine. Added the same day on the owner's word, without a card: the window resizes and maximises to the work area, words in a message can be marked, and a message has "Copy" (a picture also "Copy picture").

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3940B | **A paperclip inside the reply field** adds files; the picked files wait above the field, each with what it goes as (photo, document and so on), and nothing leaves until Send; dragging a file in or pasting a picture does the same. The paperclip is a new icon: the owner sees it before it goes in | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3941A | **"Reply" appears beside the message under the pointer** (keyboard focus and right click too); the answered message shows as a set-in quote, with "Replying to ..." and a way out above the field | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3942A | **One word under your newest**: "Read" under the newest read message, "Delivered" under a newer unread one; "Read by 2" in a group, "Played" for voice | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3943A | **The others see "read" when you open the chat**, the window in front | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3944A | **Online and typing while SoMe is in front with a chat open**, off when another window takes over. Accepted with it: you show as online and the phone holds back its notifications meanwhile | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3945A | **"online", "last seen ..." and "typing..." under the chat's name**; a group names who is typing or recording | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3946B | **Profile pictures in the chat list, above the chat and beside each message that arrives**, cut corners, initials where there is none | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3947C | **A "Groups" heading in the chat list** with your groups and "Join a group..." at its foot (the invitation-link box as drawn on the page); "New chat" stays as it is | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3948B | **A "Members" button opens a column on the right**: picture, name, "admin", "Message". The window keeps its size | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |
| 3949A | **"Sign out..." beside "Remove..." in Accounts**, a question that says what it does, then "Signed out" with "Link again..." | - | Built | Tried in a running Roda with WhatsApp | Garrio stage 6 released |

### Cards 3960 and 3970-3971: Garrio's window (21 and 22 Dec 2026)

Pages "Roda: Garrio, finding a person" (https://claude.ai/artifact/RrmNtnsZGrCcug2paAXtnx) and "garrio-window-top-bar", outside the repo.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3960C | **One search box instead of "New chat"**: matching chats first, then other people with their numbers | - | Built | Tried in a running Roda with WhatsApp | A release |
| 3970B | **The window is titled Garrio; the settings menu says "Turn chats off"**, then "Turn chats on" | - | Built | Tried in a running Roda | A release |
| 3971C | **Minimise, maximise and close as three small Roda-drawn buttons** at the far right, flat until the pointer is on them | - | Built | Tried in a running Roda | A release |
| 3972B | **Bubbles stay cut at 6 px**, as they were | - | Decided | Nothing | - |
| 3973B | **Copy is an icon in the bubble's upper right corner**, shown under the pointer; Reply was a word beside, and on 22 Dec 2026 became a folded arrow in the lower right corner. With it, a bin that deletes your own message for everyone (asked for the same day) | - | Built | Tried in a running Roda; delete tried with real WhatsApp | A release, with the engine's "delete" command |
| - | **Deleting your own message also wipes its words, photos and files from history on this PC** (the owner, 22 Dec 2026: "wipe on your own deletes", then "Wipe them too"). Deletions by others are not wiped (not decided) | - | Built | Tried with real WhatsApp and a real history file | A release with the engine that wipes |

### Section 3as: Roda settings, the setup and the Roda menu, cleared up (13 Dec 2026, cards 3010-3013, 3020-3024)

Detail rows: [section 3as](#3as-decided-roda-settings-the-setup-and-the-roda-menu-cleared-up-13-dec-2026-cards-3010-3013-3020-3024). Added on 13 Dec 2026 when decided.

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 3010A | Each part's settings on its own right-click; Roda settings keeps five pages: Look, Keys, Starting Roda, Roda and its parts, AI | large | Built | Run in the VM on 13 Dec 2026: the five pages, search finding a part page, the cards from the menu bar, the window bar, the desktop and the clock. Also seen: the info stamp's card. Not seen: rooms (one screen). No "... settings" line yet on the notification area, the screen grabber, clipboard history and the Roda menu | - |
| 3011A | One page, Roda and its parts: Roda first, then every part, one Update all, one "last looked" | medium | Built | Run in the VM on 13 Dec 2026: Roda's row, the parts, Check now and the looked line. Also seen: Update and Update all (1) with its question, answered Cancel. Not seen: a download and install | - |
| 3012A | "When you sign in": Windows only, Roda beside Windows, Roda as your desktop, in three cards; Roda's folder under it; one switch in place of the tick and both shell switches | medium | Built | Run in the VM on 13 Dec 2026: the cards, a pick and its sign-out question (answered No). Also seen: "Roda as your desktop" in force after signing out and in | - |
| 3013A | The expert lines go and Roda decides; only the developer channel stays | small | Built | - | - |
| (3010-3013, handled in code) | Dead settings removed, no restart box, one notification-area switch, the Space key, lines that cannot apply hidden, RodaPE without a status panel page, "window bar" everywhere, AI profiles watched | medium | Built | Run in the VM on 13 Dec 2026: a taken key and its "use Win+M", the Space key. RodaPE built, not run | - |

### Section 3be: The power tools menu, in place of Win+X (22 Dec 2026, cards 3986-3992)

Windows does not show its Win+X menu when Roda is the shell. Decided on the pages "Roda: Win+X menu decisions" and "Roda: which tools live in the power menu" on 22 Dec 2026. 3987B (a short list) was replaced the same day by the owner's wish for a wide, three-column menu, see-through when blur is on; 3989-3992 decide its content. Built in PR 558 (main, `0fe08f75`): `MenuBar.PowerTools.cs`, `ShowPowerToolsCommand.cs`. Win+X, Esc and the foot row were tried in the VM on 22 Dec; the rest is in the table.

| Card | What | Effort | State | Missing |
|---|---|---|---|---|
| 3986A | Roda's own menu in place of Windows' Win+X menu | medium | Built, Win+X and Esc tried in the VM (22 Dec) | To try: click outside, right-click, tool lines, Admin lines, blur. Win+X needed the keyboard hook (PR 568); Esc and the foot row PR 570 |
| 3987B | A short list (Windows' tools minus what is one click away, plus Check this PC and Startup list) | - | Replaced | By 3989B-3992A, the same day |
| 3988A | Opened three ways: Win+X, a right-click on the Roda menu button, a "Power tools" line in the Tools box. It opens under the Roda button on the primary screen's bar | small | Built, not tried | Tried live |
| 3989B | Command line: Terminal, Windows PowerShell and Command Prompt, each plain and as administrator | small | Built, not tried | Admin lines tried with Windows Terminal's launcher |
| 3990B | Settings and system: Power Options, Control Panel, Apps and Features, System, Network Connections, Device Manager, Disk Management, Services, Registry Editor, Task Scheduler, Windows Firewall | small | Built, not tried | Tried live |
| 3991B | Monitor and manage: Task Manager, Event Viewer, Computer Management, Check this PC, Startup list, Run, Resource Monitor, Performance Monitor, System Information | small | Built, not tried | Tried live |
| 3992A | A foot row of five buttons: Lock, Sign out, Sleep, Restart, Shut down | small | Built; the row at the bottom seen in the VM (22 Dec) | The buttons clicked (they do the power actions) |

### Settled, nothing to build

| Card | What | Effort | State | Missing | Waits on |
|---|---|---|---|---|---|
| 488 | Windows-key shortcuts: which ones Windows still handles | - | Answered | Tried in VM rounds, 13 to 22 Dec 2026: `shell-gap-analysis.md`, section 10 | - |
| 1611B | Alt+Tab: check in the VM what Windows shows without Explorer, then decide | small | Answered | Windows' own switcher with previews appears (VM, 22 Dec 2026, Roda 0.4.1550). Alt+Tab stays Windows' (3937) | - |
| 895 | Keep awake | - | Built | The power plan dial's flyout (3831, `PowerPlans.cs`), tried in the VM 18 Dec 2026 | - |
| 2568A | Reachability dot (port knock on menu open) | small | Skipped (overtaken by 3aq) | Overtaken by 3aq (13 Dec 2026): Roda never probes remote computers; a dot appears only where Roda knows (an open window or Tailscale peer online state) | - |
| 3007A | Built against the real agy 1.5.30 (the owner installed it and signed in); one real job ran through the scripts in a scratch folder | small | Done 13 Dec 2026 | Not run through Task Scheduler (only the scripts in a shell) | - |
| 3011A (Code room) | Done jobs only: a failed or lost job keeps its one-line note and hover tip | - | Decided 13 Dec 2026; nothing to build | A failed job's whole note and log tail can follow if wanted | - |
| 3182A | The CPU and RAM item's hover list follows the one flyout template of cards 3150-3159 | small | Overtaken | The CPU and RAM item was removed on 23 Dec 2026 (4210) | Cards 3150-3159 |
| 3384A | Old Windows games that play MIDI through Windows: watch Windows MIDI Services; when Windows lets a person pick the synth for such games, Roda offers FluidSynth with the same SoundFont there. Nothing built now (17 Dec 2026) | - | Watch item, nothing to build yet | - | Microsoft |
| 3984B | Keep as is: desk first, no pointer mode, on-screen keyboard or controller test page | - | Decided no change | - | - |
| 3985B | Keep as is: one list per tab | - | Decided no change | - | - |

| Cards | What | Status |
|---|---|---|
| 3936 | The logon-shell test list and new surfaces | The owner, 21 Dec 2026, answer B: finish the VM list, no freeze. New surfaces may go on; a VM round runs before each release, and each release report says what the last round did not cover. **Decided; a way of working, nothing to build** |
| 3937 | Roda's own switcher and Alt+Tab | The owner, 21 Dec 2026, answer A: Alt+Tab stays Windows'. Roda's switcher, when built, gets its own key and the Switch button. What each tile shows, and whether it spans every screen and desktop, stay open. **Decided; nothing built now** |
| 3938 | The height of a room's top | The owner, 21 Dec 2026, answer K (Keep as is): the menu bar (29 px) and the room bar (30 px) stay, always there (2142A) |

### Sections with nothing left in the list

**Section 3bb: Elevated programs run only from a protected place (17 Dec 2026, review cards 3402 and 3404).** Both cards were answered Yes in the code review of 17 Dec 2026 (`docs/code-review-2026-12-17.md`). Building them as the cards
word them gives no protection, found 17 Dec 2026: the hash of `python.exe` and `peroxide.py` would be kept where the signed-in
user, and any program running as that user, can write, so a program that swaps the script swaps the hash; and a "protected
copy" of `Roda.exe` or `RodaPrograms.exe` made by a setup that runs as the user needs one elevation from the user-writable
file, which is the hole itself. Roda's own programs are not signed. The search helper's copy in `%ProgramFiles%\Roda\SearchHost`
(2825) works only because an older elevated task already existed to make it. The owner, 17 Dec 2026: "A is a requisite, put it
into the roadmap", then "we do B and batch 4": until A was built the gap was accepted. A was built after that (`ProtectedFolder.cs`, PRs 416 and 421).

**Section 3ba: The info room on an old Android phone (17 Dec 2026).** Detail rows: [section 3ba](#3ba-planned-the-info-room-on-an-old-android-phone-by-feeding-phoneboxs-agent-17-dec-2026-questions-3660-3669).

**Cards 3840-3845: the Files menu's own folders (18 Dec 2026).** The owner, 18 Dec 2026: "We need to be able to reorganize this panels, add/remove new folders we want to have watched etc". Decision page (outside the repo): https://claude.ai/artifact/JHhHJdu2wWkpfTfKeb4YwH. Answered "3840A 3841B 3842C 3843B 3844A 3845A", every recommendation.

**Section 3ar: The Settings menu in blocks (14 Dec 2026, cards 3002, 3080-3086).** Detail rows: [section 3ar](#3ar-decided-the-files-menu-in-blocks-side-by-side-13-dec-2026-questions-3000-3003), under "The Settings menu". Decided on 14 Dec 2026 and built the same day (branch `claude/settings-menu-blocks-07de59`; not in main until its pull request is merged).

**Section 3w and 3x: Spyware checks and Spoke-Vigil (Roda side only).** Detail rows: [section 3w](#3w-decided-yes-spyware-checks-shared-with-ianitor-9-dec-2026-cards-2500-2505) and [section 3x](#3x-decided-yes-spoke-vigil-9-dec-2026-cards-2506-2515).

### Earlier checks of the list

Every card the owner has decided that is not built yet, or only partly built, is in the tables below, never left to a passing mention in a review. When a card is built, its row leaves this list and its detailed row (in the section linked above each table) is marked built; when a card is decided, its row is added here. Detailed rows are never deleted.

First made on 11 Dec 2026 from a check of the roadmap against the code on main (merge of PR 105); the audit itself is kept outside the repository. 130 rows: 102 not built, 28 part built (2752B became part built when quota limits on jobs were built on 12 Dec 2026; 2751A became part built when the quota strip was built on 12 Dec 2026; 2750A became part built when the Spoke-Struo repo was made on 12 Dec 2026, and 2753A and 2754B when the Claude Code adapter was merged into it the same day; 887 and 888 left the list when PR 106 built them; 2530A and 2533A, 2534A, 2535A and 2597, 2536A, 2537B and 2539A when the renaming of 11 Dec 2026 built them). 2750A to 2755A were added on 11 Dec 2026 when decided (section 3ah). 2810A to 2817A were added on 12 Dec 2026 when decided (section 3ap). The Machines panel rows (section 3aq, cards 2911A to 2937B) were added on 13 Dec 2026 when decided; slice 1 of them was built the same day: 2896A left the list, and five rows became part built. 1629B became part built on 11 Dec 2026 (3ak). A row can hold several cards. The check searched the code by what each feature does, not only by card number, so a row that says "not found" means no hit for those words. "Waits on" is what the roadmap's own row says it waits on. The effort word is the roadmap's own; a dash means the row gives none.

Not searched: the separate repositories Spoke-Vigil and Quadrum (not in this checkout), the changes inside Aesop Fenestra, and the Windows VM round results (none are recorded in this roadmap).

Audited again on 21 Dec 2026 against main f6c2a891 (Roda 0.4.1481), by reading the code, not by running it: 388 decided rows, 224 built, 54 partly built, 86 not built, 29 cannot be told. The full list, with the evidence for each row, is the file `decided-not-built-0.4.1481.md` attached to the Roda 0.4.1481 release. This table was brought in line with it: 118 rows the audit found built were removed (5 tables left empty say so), the 4 rows the audit found missing are in "Added by the audit of 21 Dec 2026" at the end, and the states of 1812C and 2362A were corrected. The detailed rows further down were marked built the same way (a "Built" note in the last column, with no per-row evidence kept; rows that are answers to questions, or that already said what is built, were left alone), and 7 rows whose built state I did not confirm (122A, 2750A to 2755A) stay as they were. Rows that say "(none)" or "(chat)" were not matched by number and were left alone.

The check also found rows that this roadmap still showed as open although the code has them. Each is marked **Built** in its own row: 898, 894, 1306 (all but a link), 1782B (all but one part), 1811B, 1813B, 1925A, the Places menu, 2041C-2051A, the task list in the clock, 494, 2630A-2641A (QEMU as a machine kind), 2580B (QEMU part), 2650A-2668A (the Android room, all but three parts), 2690A-2693A, "Add recommended programs", 1998B, 1991B and 2013.

## 1. Built, waiting for a test with Roda as the logon shell (Windows 11 VM)

- 482 (455C) watchdog: restart after a crash, Explorer after a second crash within a minute, Shift at sign-in starts Explorer.
- 483 full system menu, 485 (450C) Programs menu, 491 a bar on every screen, 493 desktop-icon keys, 499 (452A) Win+D / Win+E, 490 + 500 (453A, 454A) Roda's own installer and updates.
- 4c (821-833) file search: RodaFind window, RodaSearchHost helper, search box in the menu bar. Test list in `roda-search\DONE.md`.

## 2. Decided Yes, depends on the VM test first

- 484 Windows Settings, Task View and the notification centre when Roda is the shell.
- 486 network, volume and battery: something to click. Network part built 4 Dec 2026 (1177A-1181C, commit f0b190f):
  the menu-bar network item in both builds, with a "Network" tick in Roda Settings on the desktop. Additions built the
  same day (1190A-1202A, commit 36d70e5): Renew address, Repair, the step-by-step internet check and sign-in page,
  Details, Forget, hidden networks, public DNS, Wi-Fi radio on, bands, Windows' failure reasons, WPA3-Personal; in
  RodaPE also networks remembered on the stick and a driver search in the PC's own Windows. Volume and battery
  items built 5 Dec 2026 (1761): volume slider, mute and mouse wheel; battery charge. Gaps in
  `shell-gap-analysis.md`.
- 487 app notifications (toasts) and their history.
- 488 Windows-key shortcuts: which ones Windows still handles.
- 498 speed on a real desktop, measured.

## 3. Decided Yes, from Muelle (3 Dec; ideas only, our own C#)

Muelle (github.com/crafter-station/Muelle, MIT) is a macOS-style dock for Windows. Nothing is copied: Muelle is Rust. Where we follow its code closely, its MIT notice goes into Roda's notices.
| Card | What | Effort | Note |
|---|---|---|---|
| 933 | "Hide only when needed": the bar hides only while the active window reaches under it | medium | A third mode beside always visible and auto-hide. |
| 934 | Replace a bar that has stopped responding (hung, not crashed) | medium | Extends the 482 watchdog: a timed check that Roda's windows answer, then the crash rule. |
| 935 | Menu bar: a sign when the microphone or camera is in use (and by which program); battery levels of wireless mice and headsets that report them | medium | Both parts Yes (935A). 1926B adds location and screen capture (section 3t). |

## 3b. Decided Yes, from the shell survey (4 Dec 2026)

Survey of the Windows 11 shell against Roda and of open-source shells and tools; each card had the source file and line, licence and fix. MIT, BSD and Apache code is ported with its notice in Roda's notices; GPL, LGPL and AGPL sources are ideas only.

| Card | What | Effort | Source |
|---|---|---|---|
| 866 | Settings > Taskbar: hide Cairo's dock options that RodaBar ignores; show each again with the card that gives it a meaning. **Built** (13 Dec 2026) | small | Roda |
| 867 | RodaBar auto-hide (honour the display-mode setting); keep the bar shown while its own menu is open. Before 933 | medium | ManagedShell; RetroBar (Apache) |
| 868 | Middle-click a bar button: new copy (setting: or close); Shift reverses; Ctrl+Shift+click as administrator | small | RetroBar (Apache); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 869 | Drag a file over a bar button: that window comes forward; the same on Show desktop | small | RetroBar `DelayedActivationHandler` (Apache); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 870 | Progress strip and badge on bar buttons. **Soon** (1625, 5 Dec: "do it soon") | medium | ManagedShell data; RetroBar (Apache); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 871 | End now ("End task" until 24 Dec 2026), then Move and Size, on a bar button's menu (never Roda's own process) | small | RetroBar (Apache); **Built** (code found 21 Dec 2026, main f6c2a891); Move and Size tried in the test VM 17 Dec, End now 24 Dec |
| 872 | Minimise animation into the button (`GetButtonRect`); check `CanMinimize` first. VM test | medium | RetroBar, Cairo branch remove-noactivate (Apache) |
| 874 | Tray: own icon order by drag, kept; icons of dead programs removed | medium | RetroBar (Apache); Seelen (idea) |
| 877 | After Explorer restarts: re-initialise the window list, re-read the shell flag | small | RetroBar `ExplorerMonitor` (Apache) |
| 878 | Programs menu: often-used programs first (own launch count plus Windows' UserAssist counts); "Most used" on top | medium | Open-Shell (MIT), rofi (MIT) |
| 879 | Programs menu: match the start of each word, every typed word must match | small | Open-Shell `MatchTextInt` (MIT); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 881 | Type-to-find also finds Windows Settings pages by name. After 484's test | medium | Flow Launcher `WindowsSettings.json` (MIT); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 883 | Resolve MSI-advertised and shell-item shortcuts, so every installed program is listed | small | ManagedShell `ShellLinkHelper.GetLinkTarget`; Cairo branch better-link-target (Apache) |
| 885 | Switch user in the system menu | small | Roda; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 887 | Per-program volume and default output device in 486's volume panel | large | EarTrumpet (MIT, keep its exclusion clause). **Built** (PR 106, 11 Dec 2026), see section 3ag |
| 888 | Scroll on the volume item changes the volume; volume events instead of the polling timer | small | Core Audio (documented). **Built** (PR 106, 11 Dec 2026), see section 3ag |
| 889 | Wi-Fi list and connect. **Already covered** by the network item built 4 Dec (f0b190f, 1177A-1181C); ManagedNativeWifi (MIT) only if WPA3 or enterprise joining is wanted later | - | - |
| 890 | Test tool in the VM round: do Windows' own network, volume, battery, clock and Quick Settings panels open from Roda (URI route, then the shell's experience managers); use what works | medium | ExplorerPatcher (idea, GPL) |
| 894 | 487's design: do-not-disturb switch on the clock, automatic in full screen, urgent ones pass, history capped, same tag replaces | small | dunst (BSD-3). **Built** (found in the code, 11 Dec 2026): the switch is in the status panel (1763), not on the clock; `src/Roda.ActionCentre/AlertCenter.cs`, `DndPolicy.cs` |
| 897 | Keyboard-layout item reads the focused thread (`GetGUIThreadInfo`): right layout in Teams, WebView2, new Notepad | small | ManagedShell 5e19e4d (Apache); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 898 | Week numbers (`W`, `WW`) in the clock formats; only unquoted W is replaced | small | Cairo 3d657f1 (Apache). **Built** (found in the code, 11 Dec 2026): `src/Roda.Clock/IsoWeek.cs`, tests in `src/Roda.Clock.Tests/ClockTests.cs` |
| 900 | Recycle Bin icon on the desktop: full / empty, Open, Empty | small | documented shell calls; YASB (MIT); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 901 | Alt+F4 on the empty desktop opens Shut down every time; one box only | small | Cairo 5f1b985 (Apache) |
| 902 | VM round also checks: Win+K, Win+P, safely-remove icon, dead tray icons, Win+V, volume pop-up, Win+arrow snap, permission to read notifications (decides 487), 890's routes | small | - |
| 903 | Win+1..9 (488): Shift+Win+N starts a new copy; Win+N on the window in front minimises it | small | RetroBar (Apache); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 907 | ManagedShell 0.0.337 to 0.0.374 (mixed-DPI second screen as shell, DeferWorkArea, separate window list per bar); five `GWL_*` call sites change. Before the VM round. **Built 4 Dec 2026** (bd34a37, merged dcf9576), in both publishes 11:17; still to test as the shell in the VM round | medium | ManagedShell (Apache) |
| 908 | Screen-list reset looks for `screens` and `s_screens` (needed for .NET 10). **Built 6 Dec 2026** (the .NET 10 switch); virtual screens were added and removed in a test VM, 25 Dec 2026, a real one not | small | Cairo 6306375 (Apache) |

## 3c. Decided Yes, from PowerToys (4 Dec 2026)

PowerToys (microsoft/PowerToys) is MIT; its launcher also carries Wox's MIT notice, and Window Walker was forked from Betsegaw Tadele's windowwalker: all three notices go into Roda's notices. The owner: "if powertoys are MIT license, we will steal like ravens". Paths below are in PowerToys' `src\modules`.

| Card | What | Effort | Source |
|---|---|---|---|
| 878, 879 | (already Yes) Port PowerToys Run's matcher and launch counter as the code for these two; the same matcher gives 880's loose letters almost for free | - | `launcher\Wox.Infrastructure\StringMatcher.cs`, `Wox.Plugin\UserSelectedRecord.cs:47-55`, `Result.cs:196-203`; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 911 | Sums in the Programs search box (decimal comma handled); Enter copies the answer | medium | `launcher\Plugins\Microsoft.PowerToys.Run.Plugin.Calculator` (Mages package, MIT); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 912 | Find an open window by typing: a "Windows" group in type-to-find, Enter brings it forward | medium | `launcher\Plugins\Microsoft.Plugin.WindowWalker\Components\Window.cs`, `FuzzyMatching.cs`; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 913 | Commands by typing: lock, sleep, hibernate, sign out, switch user (885), restart, shut down, empty Recycle Bin (900), my IP; "week" and "date" answers | small | `launcher\Plugins\Microsoft.PowerToys.Run.Plugin.System\Components\Commands.cs:43-217`; TimeDate plugin; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 915 | VM round: install PowerToys with Roda as the shell; check its tray icon, FancyZones, PowerDisplay, Awake, Keyboard Manager. If they work, 892, 895 and 904 need no Roda code | small | - |
| 918 | "This file is in use": when a delete or move on the desktop fails, show the program that holds the file, with End task. **Built 25 Dec 2026** for files; not for folders, which Restart Manager does not answer for | medium | Windows' Restart Manager (documented); nothing was taken from File Locksmith |

## 3d. Decided Yes: a screen grabber (4 Dec 2026)

The owner uses a screen grabber all the time and is not happy with Windows' Snipping Tool: it only sometimes copies to the clipboard, saves only PNG, and saves on its own to one fixed folder.
| Card | What | Effort | Source |
|---|---|---|---|
| 919A | Roda's own grabber, not Windows' Snipping Tool | large (whole item) | - |
| 920A | Keys: PrintScreen = crop, Alt+PrintScreen = the window in front, Ctrl+PrintScreen = the whole screen; also a camera button on the menu bar. VM test: does Roda get Print Screen while Windows' "Use the Print screen key to open screen capture" is on | small | - |
| 921A | Crop while grabbing: the screen freezes, drag a rectangle or click a window, Esc cancels; correct on scaled and mixed-DPI screens | medium | Captura `RegionPickerWindow.xaml.cs` (MIT, WPF); capture with `CopyFromScreen` as in PowerToys `PowerOCR\Services\ScreenCaptureService.cs` (MIT) |
| 922C + 923 | After a grab, a setting with three choices: save and copy (default) / save only / copy only. "Save" always means a Save As box, never a fixed folder (923, the owner: "It asks before saving, like a good tool should"); it opens in the folder used last. When the choice includes copying, the copy happens every time | small | - |
| 924 | JPG by default (PNG offered in the Save As box); name `YYYY-MM-DD hhmmss - program/window name` (characters Windows forbids in names are removed) | small | - |
| 925B | Settings: a delay (none / 3 / 5 / 10 s) and "include the mouse pointer". The owner has never seen a delay work right: the delay starts after the key or button, the countdown shows, and the grab happens after it; tested in the VM round | small | - |

ShareX and Greenshot are GPL: ideas only. ScreenToGif (MS-PL) is left out. Captura's and PowerToys' MIT notices go into Roda's notices.

**Built 4 Dec 2026** (commit cf15ed6, merged 1939241); in RodaPE too from bd3131d (the owner: "Publish it to the RodaPE build too"; there the first Save As opens on the Ianitor stick), published to `roda-build\publish-pe` 4 Dec 01:51. Both builds: project `Roda.ScreenGrab` (+ 25 tests), the camera item, the Print Screen keys, Settings > Menu Bar > Screenshots, `THIRD-PARTY-NOTICES.md`. Look per the owner: a rounded, soft, thin frame; 70 % dim outside, a faint blue wash inside. Tried on a laptop through a test harness; still to test inside Roda and in the VM round (does Roda get Print Screen while Windows' own Print Screen setting is on; does the delay catch an open menu).

**The text extractor (9 Dec 2026).** The owner had asked for the text extractor with the screen grabber; on 4 Dec only its screen capture was taken from PowerToys (921A) and the text reading itself was never carded, so it was missing. Now built: "Copy text from an area" in the camera menu and Win+Shift+T (PowerToys' key) crop an area, Windows' own reader (Windows.Media.Ocr: offline, the languages installed in Windows) reads it, and the text goes to the clipboard as plain text, with a note at the mouse ("Copied 3 lines of text", "No text found"). Ported from PowerToys Text Extractor (`PowerOCR\Helpers\OcrExtensions.cs`, `ImageMethods.cs`, MIT): small grabs are enlarged 2x before reading, Chinese and Japanese words are joined without spaces. The build stays `net10.0-windows`: `Roda.ScreenGrab` references Microsoft's two WinRT projection files (`Microsoft.Windows.SDK.NET.dll`, `WinRT.Runtime.dll`) straight from their package, so no project, path or installer step moves. Desktop build only: Windows PE has no reader, so RodaPE leaves the DLLs out (24 MB), hides the item and does not register the key. Tested 9 Dec on a Windows 11 test PC: Windows' Norwegian (nb) reader read two lines of 14 pt text exactly; at 9 pt one "l" came out as "I". Languages (the owner: "Do we need additional dictionaries to capture different languages?", "also french and spanish, please"): Windows reads with the first language in the user's Windows language list that has a reader (here nb; en-US is installed too). With the nb reader, English, Norwegian (æøå) and German (äöüß) read exactly; French and Spanish lose their accents to Nordic letters ("à" became "å", "ô" "å", "ç" "q", "ñ" "fi", "¿" "i"); Russian (Cyrillic) came out as nonsense. Those need their own reader installed in Windows and a way to pick it. So (the owner: "Yes, both"): the camera menu got "Read as" under "Copy text from an area": "Windows' choice (…)" first, then every reader installed in Windows, the chosen one ticked and kept in settings (`ScreenGrabTextLanguage`; a reader later removed from Windows falls back to Windows' choice). French and Spanish readers were installed on the test PC to test it (Windows' optional features `Language.OCR~~~fr-FR` and `~~~es-ES`, no restart): with its own reader French read exactly, and Spanish was right except the opening "¡", read as "i". Same day, the owner on "Send to AI" in the camera menu: "As it is now with copy to clipboard, that does the same job"; Settings > Menu Bar > Screenshots got "Show Send to AI in the camera menu", off by default ("tick off send to ai by default"); Shift+Print Screen keeps its own tick in the Keys list.

### 3d, 9 Dec 2026: grabs in the status panel

The owner, 9 Dec 2026: "should the screengrabs post to the side panel when the panel is open instead of shown as toasts?"; the three questions after it answered in chat (no cards).

| What | Size | Note |
|---|---|---|
| While the status panel is pinned open on the screen a grab was taken on, a copied grab goes into the panel instead of the corner picture (2218B): a "Screen grabs" block of its own above the alerts, the last 3 grabs, newest on top. Each has a thumbnail, the program's name and the time, "Save..." (the Save As box, 923) and an x; "Clear" empties the block, which hides when empty. Kept only while Roda runs. Panel closed, only slid open, on another screen, or behind a fullscreen program: the corner picture, as before | small | Built 9 Dec 2026 (branch claude/screengrab-in-panel): `PanelGrabs.cs` (rules, tested), `PanelWindow.Grabs.cs`, `ScreenGrabber.PostToPanel`. "Copy text" on each entry added with the text extractor (PR 56, 9 Dec, the owner: "Yes, add it"): beside Save..., it reads the kept grab with the camera menu's "Read as" reader and copies the text; hidden where Windows has no reader |

## 3e. Decided Yes, from the GitHub sweep (4 Dec 2026)

A wide GitHub search for Windows 11 shells, taskbars, docks and tray tools (about 100 projects, with licences and file paths). MIT, BSD and Apache code is ported with its notice in Roda's notices.

| Card | What | Effort | Source |
|---|---|---|---|
| 1302 | 930's jump lists are read with Eric Zimmerman's JumpList library (NuGet, netstandard2.0) instead of a port of Muelle's Rust reader; one program's list is read on right-click. The owner: "see if we can do something about that memory usage" (the library is heavy on big file sets: measure, and read only the one file needed). Pin and unpin from the menu, if wanted, from AppSwitcherBar's `JumpListService2.cs` | medium | EricZimmerman/JumpList (MIT); adamecr/AppSwitcherBar (MIT) |
| 1303 | 935's mic and camera sign reads Windows' privacy records (`CapabilityAccessManager\ConsentStore`, "in use" = start time with no later stop) and watches the key; audio sessions as a second check for the mic | small | PearUI `src/PearUI/Core/PrivacyUsage.cs` (MIT); silence `src/main_parts/audio.rs` (Apache-2.0) **Built**, see "Built, still to try". |
| 1304 | 935's mouse and headset batteries: only the standard routes (Bluetooth battery level 0x180F/0x2A19, and the level Windows itself knows); no vendor protocols, except Logitech's HID++ for its mice and keyboards (the owner, 12 Dec 2026, on OpenLogi.net: "We can probably add this next to the language chooser"; read through OpenLogi.net, MIT, `ThirdParty/openlogi-net`; questions 2890-2892, answered 13 Dec 2026: 2890C, 2891B, 2892A). A time limit on the scan; every few minutes, not constantly (Logitech: when Windows reports a device coming or going, when the pop-up opens, and every 15 minutes while the screen is on). The owner: "Do not scan while the windows screen is off" | medium | battery-hub `src/main/batteries/BleBatteries.cs`, `SystemBatteries.cs` (MIT) |
| 1305 | 487's notifications come from Windows' documented notification listener (`UserNotificationListener`), not from Windows' notification database file | medium | Atrium Desktop `native/core/shell/notification_listener.cpp` (MIT); GyroShell `NotificationManager.cs` (BSD-3); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1306 | 894's do not disturb holds back only what Roda shows; Windows' master switch is left alone (a "Windows notification settings" link instead) | small | **Built** (found in the code, 11 Dec 2026), the 'Windows notification settings' link is on Roda settings' Status panel page: `DndPolicy.cs`, `src/Roda.MenuBarExtensions/ActionCentreSettingsAdapter.cs` |
| 1308 | A safety journal: before Roda moves or hides another program's window (931's peek, 904, 905), it writes it down; the restarted Roda (482) puts the windows back | small (in each card) | StageManager `StageManager.Core/WindowParker.cs`, `OffScreenRescue.cs` (MIT) |
| 1309 | VM round: kill Roda and look at a maximised window; if the dead bar's space stays reserved, the watchdog resets the work area before it restarts anything | small | DevShell `Interop/AppBarDock.cs` (MIT, the note) |

New sources for cards already decided (no question needed): 933 PearUI `Dock/DockWindow.xaml.cs:735-760`, Atrium `native/core/bar_stacking.cpp`; 931 WindowScatter `ThumbnailManager.cs`, and DevShell's note that DWM thumbnails draw nothing in a transparent popup (`Interop/WindowPreview.cs`); 900 Files' folder watch on `$RECYCLE.BIN` (`RecycleBinCatalog.cs`, MIT file; Files has two licences, read each file's header); 881 Atrium's Settings-page table (`system_search_scope.cpp`); 888 tb-vol-scroll's step rule; 878-880 SemanticStart's `NameMatcher.cs` for acronyms. Not to be read: ExplorerEx (built from leaked Windows source); Explorip is non-commercial. Nothing open-source found for 899, 870 or 874.

## 3f. Decided Yes: Roda's action centre (5 Dec 2026, cards 1760-1768)

The action centre is now called the status panel (2534A, section 6).

The owner's own design, in his words in `docs/action-centre-design.md`; ideas from other shells in `docs/action-centre-survey.md`. Desktop build; RodaPE keeps hiding the Windows Action Center item (1530A). Build status (5 Dec 2026, branch `claude/action-centre-ab5678`): slice 1 is built (project `Roda.ActionCentre`, tests in `Roda.ActionCentre.Tests`): the panel with edge open/close and pin (1760A), the two strips (1777, 1778; the five round icons are shown but not wired yet, 1761 and 1765 are slice 3), the do-not-disturb switch with the urgency rules and fullscreen toast (1763, 1767, 1768 fullscreen part, 1772-1774), alerts that stay until dismissed, expiry and a history (1762). Slice 2 is built too: disk on fixed drives (1769), CPU temperature through Windows' thermal zone counter (1770; on the owner's laptop this reads one ACPI zone, not the CPU package, so a real CPU reading needs a hardware driver and is undecided), Windows Update through the Windows Update Agent (1771), each posting only when its level changes. Also in: a power strip at the bottom of the panel with Sleep, Log off, Restart and Shut down (1780, the owner 5 Dec: the Roda menu keeps its own entries too, "for now"). Slice 3 is built: the five objects (Wi-Fi, volume, battery, Bluetooth, brightness) sit in the action centre or the menu bar, never both, all five in the panel on a fresh install (1761, 1775); they move by dragging (panel to bar, and bar to panel, which opens the panel at the edge during the drag), by right-click ("Move to ..."), and from a "where each item sits" list in Roda's settings (1765). Wi-Fi is the existing network item; volume (slider, mute, wheel) and battery (percent, charging) are new small items; Bluetooth and brightness are dimmed stand-ins that move too until 891 and 892 are built. With the action centre ticked off, the old behaviour returns. Not built: Windows notifications (1764), screen-sharing detection, history kept across restarts. It replaces the menu-bar item that only opens Windows' own Action Center, and it carries 487, 894, 1305 and 1306 inside it.

| Card | What | Effort | Source |
|---|---|---|---|
| 1760A | A panel on the right, full height: opens when the pointer goes near the right edge, closes when it leaves, stays open when pinned. The permanent icons (settings, the movable objects, pin) sit in a strip at the TOP; alerts below; wide enough for a toast | medium | swaync (GPL, idea only) |
| 1761 | Wi-Fi, volume, battery, Bluetooth and brightness can each sit in the menu bar or in the action centre, never both (no double icons). Bluetooth (891) and brightness (892) are planned for this panel | medium | - |
| 1762 | Alerts stay until dismissed; a history can be opened; some alerts carry an expiry time. Sources of alerts: low disk space, CPU overheating, Windows Update status, programs, and Windows notifications (1305) | medium | dunst (BSD-3) |
| 1763 | Do not disturb: a switch in the panel (894, 1306: holds back only what Roda shows) | small | dunst, KDE (idea) |
| 1764 | Windows' own notifications are shown too, through 1305's `UserNotificationListener`; VM check first (484, 902) | medium | Seelen UI (AGPL, idea only); Atrium Desktop (MIT); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1765 | An object moves between the bars by dragging, by right-click, and from a Roda settings page | medium | - |
| 1766 | Sound effects on alerts: Later | small | - |
| 1767 | Alerts have an urgency; urgent ones (overheating, very low disk) break through do not disturb, the rest wait | small | dunst (BSD-3) |
| 1768 | Do not disturb also turns on by itself in fullscreen and during screen sharing (a meeting) | small | KDE (idea); Roda's `FullScreenHelper` already tracks fullscreen |
| 1769 | Disk space on every drive: yellow under 10 % free, red under 5 %; red is urgent | small | - |
| 1770 | CPU temperature: green to 70 C, yellow 71-84, red from 85 (85 itself is my reading); red is urgent | small | - |
| 1771 | Windows Update: yellow = updates waiting, blue = restart needed, red = an update failed; not urgent | small | - |
| 1772-1774 | Urgent (disk red, CPU red) breaks through the do-not-disturb switch. While a fullscreen app runs (automatic do-not-disturb), urgent alerts show as small toasts instead of in the panel (1774, replaces "held"); a per-alert rule decides whether an alert may show as a toast over a fullscreen app. Screen sharing for urgent ones: not confirmed | small | - |

Links to program and hardware settings (Windows system and other settings) sit in their own strip of Windows tools, directly under the strip of Roda's own icons (1777, replaces the "same strip" answer 1776). The strip holds Settings, Windows Update and Display (1778); no Network link: a gap in network settings is fixed in Roda's own network item (486); 881 (Settings pages in search) uses the same list.

The countdown timers, the stopwatch and the alarms (1911B, 1921B, 1922A; redone 7 Dec 2026, cards 2170-2184) are
folded away behind a clock icon in the Windows tools strip. Clicking the icon opens a block with three tabs: Timer, Stopwatch and Alarms.
While something is going, it has a small live card above the alerts, and the icon turns amber. Decision page:
`roda-stopwatch` (outside the repo).

| Card | What | Size | Source |
|---|---|---|---|
| 2170A-2172A | The block opens in place above the alerts, on the tab used last, and folds itself after a timer starts, an alarm is added or the panel closes | small | - |
| 2173A, 2175A | Several timers at once, each with a live card (name, time left, a thin line for how much is left, Pause, Stop); the stopwatch's card has Lap too | small | - |
| 2174A, 2178A | Laps with lap time and total, the fastest and slowest marked; right-click copies the time or the laps (tab-separated, for Excel) | small | - |
| 2177A | Timers and the stopwatch carry on through a restart; a timer that ended meanwhile says so | small | - |
| 2179A | The mark beside the clock is filled while something runs and hollow while something is paused. **Built 25 Dec 2026** on the Timers button (2553A, 2953B), where the mark stands now | small | - |
| 2180A-2182B | "Other..." takes a length in the search box's words and a name; "Add alarm..." has a time, a name and day buttons; the three timer buttons are set in the Clock group of Settings | small | - |
| 2183A, 2184A | "Again" on a timer's alert, "Snooze 10 min" on an alarm's | small | - |
| - | Egg timer: "Egg..." on the Timer tab gives Soft, Medium and Hard (6, 8 and 10 min from when the water boils), each a named timer; the lengths are set in the Clock group of Settings | small | - |

Found in use (the owner, 9 Dec 2026, no card yet): "The pinned sidebar panel is overlapping even mstsc in fullscreen. That is not good". Fixed on branch `claude/status-panel-fullscreen`: a pinned status panel, and a pinned program panel, now get out of the way of a full-screen program in front on their screen (a Remote Desktop window, a game, a video), and come back when it leaves the front. Before this only an unpinned panel was kept shut (1768). Fullscreen is read from ManagedShell's `FullScreenHelper`, the same list the menu bar uses, and counts only on the panel's own screen (`ScreenEdges.HasFullscreenProgram`). The pinned width stays reserved meanwhile (the full-screen window covers it anyway; releasing it would resize every maximised window twice). Rule in `FullscreenYield.cs`, tested in `FullscreenYieldTests.cs`.

## 3g. From the feature go-through (5 Dec 2026, cards 1611 and 1620-1659)

The owner went through every feature against the Windows 11 shell. Changes from his answers:

| Card | What | Effort | Note |
|---|---|---|---|
| 1621B | Pinned programs taken off RodaBar ("if it is just pinned icons, then forget them"). The keep-on-top pin on title bars (854A) stays. 873 and 932 are dropped with them | small | **Done 5 Dec** (this commit). The vertical dock on the left became the app bar (1798A, section 3i) |
| 1629B | The menu-bar search box becomes the launcher: programs, files, sums, commands. Alt+Space grows it into a big view that fits the screen (a mockup first). It should keep some of Launchy's feel: a few letters and Enter, and it learns what you pick. Roda claims Alt+Space as soon as it starts. If another program already holds the key (the Gemini, ChatGPT or Claude app, for example), Roda says which one, so its shortcut can be changed in that program's settings | large | Flow Launcher (MIT) as reference. Launchy (GPL) for the feel only, no code |
| 1643A | Roda's own clipboard history (896), local only: text, images, and copied files; search, pinned items, Undo bar, privacy filter. Plain RFC-4180 `history.csv` + `blobs/` in `RodaFolder.Clipboard`. Desktop build only (2990A–2997A, answered as 2920A–2927A, 13 Dec 2026) | medium | **Built 13 Dec 2026** (`src/Roda.Clipboard`, `src/Roda.Clipboard.Tests`, `src/Roda.MenuBarExtensions/Clipboard`); selectively ported patterns from `Jeric-X/SyncClipboard` (MIT, without LGPL `SharpHook`/`Magick.NET`) |
| 1637 | Bluetooth (891) and brightness (892) are Planned, in the action centre (1761); media keys (893) stays Later | - | - |
| 1652A | Follow the Windows light/dark setting (496's first part) | small | Done 6 Dec (1875B, section 3o) |
| 1653A | Screen readers and keyboard-only use (497), before a release that is called finished | medium | - |
| 1611B | Alt+Tab: check in the VM what Windows shows without Explorer, then decide | small | VM round **Answered** 22 Dec 2026, see "Settled, nothing to build". |
| 1620 | Switch and Window list both stay until Alt+Tab is decided (1611) | - | - |
| 1622 | A bar on every screen: keep; test in the VM round | - | - |
| 1649A | Cairo's video wallpaper removed | small | **Done 5 Dec** (this commit) |

Dropped: 873 (pin by dragging), 906 (grouping when crowded, 1627B: "I hate autogrouping"), 932 (pins grouped), the video wallpaper. Moved to Later: 930 jump lists (1624B: mockups before it is planned again, showing how they work with the programs on the bar), 931 window previews (1623B).

## 3h. Decided Yes: Accipio and virtual machines (6 Dec 2026, cards 1781-1792)

| Card | What | Size | Source |
|---|---|---|---|
| 1781A | Accipio gets a JSON channel for Roda: download status, finished and failed events, add a link, show the window. Roda shows downloads on the menu bar's Downloads item, posts finished and failed ones as action-centre alerts, and passes a link dropped on the menu bar to Accipio | medium | Accipio `core/ipc.py` (ours) |
| 1782B | Hyper-V machines and WSL distributions in Roda: a menu-bar menu to start, stop and connect; each machine on its own virtual desktop (494); state changes as action-centre alerts. Never moves the laptop's running VMs | medium | **Built** (found in the code, 11 Dec 2026): the Machines menu with Hyper-V and WSL (`src/Roda.Machines/HyperV.cs`, `MachinesService.cs`) and its alerts (`src/Roda.MenuBar/MachinesMenu.cs`); each machine on its own virtual desktop is not in the code (listed under Decided, not built) |
| 1791 | VirtualBox machines in the same menu, through `VBoxManage`: after the containers (1944D, 1958B) | medium | - |
| 1792 | VMware Workstation machines in the same menu, through `vmrun`: after VirtualBox (1944D) | medium | - |

## 3i. Decided Yes: one look, the app bar and developer tools (6 Dec 2026, cards 1794-1808)

Built on the action-centre branch, not yet merged into main: 1794-1797 and 1803-1808. Next: the app bar (1798-1800).

| Card | What | Size | Note |
|---|---|---|---|
| 1794C | The menu bar, the action centre and RodaBar share one look: solid navy with a thin line on the inner edge. All three take their colours from the same theme keys, so a see-through theme can follow later | small | Built |
| 1795A | A 10 px strip at the right edge of the screen is kept free of programs, as RodaBar's space is; the action centre opens from it | small | Built |
| 1796A | A pinned action centre keeps its width free: maximised windows end at the panel and grow back when it is unpinned | small | Built |
| 1797A | An action centre on every screen whose right edge is free (no screen beyond it); it opens on the screen the pointer is on, one panel at a time | small | Built, then changed by the rail (2788B, 13 Dec 2026): the panel stands on one screen, the main one if its right edge is free, else the first whose is |
| 1798A | The app bar: the left-hand mirror of the action centre. Hidden until the pointer rests at the left edge, then a panel of pinned and open programs, with an icon and a name on each line; the same pin, strip and colours | medium | Next |
| 1799A | Where a screen's left edge meets another screen, the app bar opens from a 10 px strip kept free on that side | small | Next |
| 1800A | The first app bar shows pinned and open programs only; groups and window previews come later | - | Next |
| 1803A | The menu bar is 29 px tall (was 23), with icons and text centred, so it no longer touches the open action centre | small | Built |
| 1804A, 1806B | Developer tools: a private channel through which scripts and AI assistants run by the user can see and drive Roda (status, the panel, test alerts, pictures of Roda's own windows, the log, settings), also from a terminal as `Roda.exe /ctl`. Off until "Developer tools" is ticked in Settings; never in RodaPE. `Roda.exe /quit` ends Roda cleanly in every build, RodaPE too | medium | Built |
| 1805A | An MCP server for building and testing Roda with an AI assistant, in the repository only (`dev/Roda.Mcp`); never installed for users | small | Built |
| 1807A | If Roda ends unexpectedly, Explorer's taskbar setting is put back, by the watchdog or at the next start | small | Built |
| 1808A | No keep-on-top pin on title bars that programs draw themselves (Chrome, VS Code, Teams) | small | Built |

## 3j. Decided Yes: other users and remote desktop (6 Dec 2026, cards 1809-1813)

| Card | What | Size | Source |
|---|---|---|---|
| 1809C | Programs can run as another user: "Run as another user..." on the right-click menu in the app bar and the launcher. Windows asks for the password; Roda never sees it. A virtual machine signed in as another user opens from the Machines menu (1813B). On Windows editions that allow several people to be signed in at once, another user's session on the same PC opens in a window over remote desktop. Roda never changes Windows' own files to allow this | medium | - |
| 1810C | Remote desktop: a list of saved connections (name, address, user name) that opens Windows' own Remote Desktop program. Next, sessions shown inside Roda's own windows, each on its own virtual desktop like the virtual machines, with connects and drops as action-centre alerts. Passwords stay in Windows' Credential Manager; Roda stores none | small, then large | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1811B | Remote desktop (RDP) and SSH in the first build. SSH opens in Windows Terminal, with Windows' own SSH | small | **Built** (found in the code, 11 Dec 2026): `src/Roda.Machines/Launchers.cs` (Windows Terminal with ssh.exe, mstsc.exe), `RemoteImport.cs` |
| 1812C | Connections into this PC too: an action-centre alert while someone is connected in, and a setting that lets others connect by remote desktop. It stays on until it is turned off; only changing it asks for administrator rights. Roda works as the desktop inside an incoming session. Not on Windows Home, which cannot accept remote desktop | medium | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1813B | One "Machines" menu in the menu bar for virtual machines, WSL and remote computers (with 1782B); the launcher finds a connection by its name | small | **Built** (found in the code, 11 Dec 2026): one Machines menu, `src/Roda.Machines/MachinesService.cs` (section 3l: merged) |

## 3k. Decided Yes: wallpaper and signing in (6 Dec 2026, cards 1850-1864)

Roda is the logon shell only for a Windows user who chooses it; it is never switched on for everyone on a PC (1858). The sign-in page, the lock screen and Ctrl+Alt+Del stay Windows' own; Roda never changes Windows' files to alter them.

| Card | What | Size | Source |
|---|---|---|---|
| 1850B | Roda's own wallpaper page, the same whether Roda runs beside Explorer or as the shell. Beside Explorer, Roda hands the choice to Windows; as the shell, Roda draws it. A change made in Windows Settings shows up in Roda too | medium | - |
| 1851C | Several screens: the same picture on every screen, each fitted to its own screen; a picture for each screen, picked on a drawing of your screens; or one picture spread across all of them | medium | - |
| 1852A | Each virtual desktop may have a wallpaper of its own, with the same choices; a desktop without one uses the main wallpaper. With 494 | small | - |
| 1853A | A slideshow from a folder: a new picture every so many minutes, in order or shuffled, a different picture on each screen | small | - |
| 1854A | A solid colour as the wallpaper, picked with a colour picker; the same colour fills the edges around a picture that does not fill the screen | small | - |
| 1855C | Desktop icons on more than one screen: the desktop overlay (Win+Shift+D) opens on the screen the pointer is on, and each other screen can show a folder of its own | medium | - |
| 1856B | The lock-screen picture is set from Roda's wallpaper page too, and, with administrator rights, the look of the sign-in page through Windows' own settings: its picture, without the blur, and the accent colour. After the wallpaper work | small | - |
| 1857A | RodaPE draws its wallpaper on every screen, each fitted to its own screen | small | - |
| 1859A | Two more ways back to Explorer: "Start Explorer for this session" in Roda's system menu, and an uninstaller that makes Explorer the shell again for every user on the PC who had chosen Roda. The first is built (25 Dec 2026); the uninstaller is left | small | - |
| 1860C | The first sign-in with Roda as the shell asks "Keep Roda as your shell?"; with no answer within a minute, Explorer comes back. An action-centre alert says how to get back later. Built 25 Dec 2026 | small | - |
| 1861B | As the shell, Roda also starts the Store apps you have set to start at sign-in, and runs Windows' Active Setup as Explorer would, but only after each entry has been checked against what Roda does not want (ads, suggested apps, programs putting themselves back) | medium | - |
| 1862C | Windows' virtual desktops are part of Explorer. As the shell, Roda first works without them (virtual machines open as windows on the one desktop); Roda's own virtual desktops for the shell come later | small, then large | - |
| 1863B | The first VM test with Roda as the shell checks the basics first: switching on, signing in, the ways back, what starts at sign-in, the wallpaper on each screen, and whether virtual desktops and Windows' own Settings pages work. The rest of section 1 and 2 follows | - | - **Done**, see "Built, still to try". |
| 1864A | As the shell, a Roda start-up screen from sign-in until the bars and the desktop are ready. After the VM test | small | - |

## 3l. Decided Yes: the Machines menu and feature desktops (6 Dec 2026, cards 1930-1951)

Built and merged into main: step 1, the Machines menu (1930A-1936B, 1943A, 1947A, 1948B, 1949A, 1951B, and 1813B's search by name). Shown once in a running Roda; its actions not yet tried on a machine.

Built in this order (1942A): 1. the Machines menu, then containers in it (3r), then VirtualBox and VMware in it; 2. Roda's own remote desktop window; 3. feature desktops on a whole screen, machines first, then media; 4. virtual desktops (494) and feature desktops on them. Roda never installs a virtual machine program: each one shows in the menu only when it is on the PC.

| Card | What | Size | Source |
|---|---|---|---|
| 1930A | The Machines menu sits after Places on the left of the menu bar, always there. Its sections show only what the PC has: virtual machines, WSL, remote computers. With nothing in it, it offers "Add a remote computer..." | small | - |
| 1931A | A click on a machine connects, starting it first if it is off; the rest is in its submenu. A machine that is starting can be stopped at once, without waiting for the start to finish | small | - |
| 1932C | Connect opens a Hyper-V machine in Windows' own VMConnect; "Connect with Remote Desktop" joins the submenu once it is proven | small | - |
| 1933A | Shut down, Save, and Turn off, which asks first | small | - |
| 1934B | Roda keeps its own list of remote computers, and offers to add the ones Remote Desktop Connection and SSH already know, never with a password | small | - |
| 1935A | If the account may not use Hyper-V, the menu says so and offers to allow it (administrator rights, once) | small | - |
| 1936B | Action-centre alerts only for what Roda did not do: a machine that stopped or was saved by itself, a dropped remote session, a start that failed | small | - |
| 1943A | Windows Sandbox in the menu (Start, Connect, Stop) where Windows has it switched on | small | - |
| 1947A | All virtual machines in one list, each tagged with the program that runs it when there is more than one | small | - |
| 1948B | "New machine from a disk or disc...": a Hyper-V machine from a .vhdx or .vhd file, or one that starts from an .iso; other formats only through a converter already on the PC | small | - |
| 1949A | WSL distributions that belong to other programs, such as Docker's, are hidden, with "Show hidden ones" | small | - |
| 1951B | Your own folders in the menu ("Work", "Home lab") for remote computers and virtual machines alike | small | - |
| 2121A | Databases in the Machines menu, as their own group at the bottom under a "Databases" heading. A click opens one in the program chosen for it (for example SQL Server Management Studio or DBeaver). Roda stores no passwords; they stay in that program or in Windows' own credential store | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1944D | VirtualBox, then VMware Workstation, after the containers (1958B) | small each | - |
| 1950A | Roda's own remote desktop window starts on Windows' own remote desktop part. FreeRDP is tried against it first, and Roda will probably move to a FreeRDP client of its own that can be improved, for example for the black screen after repeated drops | large | FreeRDP (Apache 2.0) |
| 1937C-1941B | Feature desktops: a desktop given over to one program or one kind of program, which fills it as part of the desktop (a media desktop, a machine's desktop). On a whole screen or on a virtual desktop; between Roda's bars, or truly full screen with a tick; machines only through Roda's own remote desktop window; the desktop's icon keeps its number, with a small mark for the kind | large | - |

## 3m. Decided Yes: feature desktops (6 Dec 2026, cards 1960-1973)

Feature desktops are now called rooms, and the feature bar the room bar (2530A, 2533A, section 6). A room can also open in a window (2531A, 2532A).

A feature desktop gives one screen to one task (media, a machine, hardware readings, a web page, an AI) and keeps every other window off it. It is step 3 of the order in 1942A, on a whole screen first; feature desktops on virtual desktops come with 494.

**First slice built 7 Dec 2026** (branch `claude/media-desktop-22c3b6`, not merged): the media desktop on a whole
screen, with its own bar, the guard that keeps other windows off, and the three layouts; tried on a second screen.
**Second slice built 7 Dec 2026** (same branch, tried live 7 Dec with two test players; the unplug pause not yet): title bars and edges hidden (1938D), Windows'
media controls (the playing title on that screen's bar only, one player sounding, pausing on unplug), efficiency mode
for the programs not seen (1991B).
**Third slice built 7 Dec 2026** (branch `claude/media-desktop-slice3-e504f5`, tried live 7 Dec): a "Feature desktops"
page in Roda's settings with a drawing of the screens (1960C), "Make this screen a feature desktop..." on Roda's desktop
menu, memory and processor use when resting on a program on the media bar, and the feature wallpaper with one line of
the installed players (2157A). Still to come: site apps, changing the lists, and the other kinds.
**The Web page kind built 7 Dec 2026** (PR #11): a list of pages, each in its own
window that the three layouts arrange; Roda's own window with Edge's web engine, or your browser's app window for a
page that needs your own sign-ins; Back and Reload on the bar; a quiet page that tries again when a page cannot be
reached. Still to come: site apps, changing the lists, and the Machine, Hardware and AI kinds (the AI kind: built the same day, section 3n).

| Card | What | Size | Source |
|---|---|---|---|
| 1960C | A feature desktop is made from the screen itself (right-click its menu bar or desktop, "Make this screen a feature desktop", then the kind) or on a "Feature desktops" page in Roda's settings, with a drawing of the screens | small | - |
| 1961C | Five kinds come ready-made: Media, Machine, Hardware, Web page and AI (1975B). Their lists of programs can be changed, and "Your own..." makes any other kind | small | - |
| 1962A | Streaming sites (YouTube, NRK TV, Netflix) go to the media desktop as site apps installed from Edge or Chrome, so the browser's own sign-ins and copy protection work | small | - |
| 1963B | Other windows are kept off the screen: one that opens there moves to the screen you last worked on, and one dragged there goes back to where the drag began. The feature program's own windows are allowed | medium | - |
| 1964B | No app bar or action centre on a feature desktop's screen; alerts show on the other screens. The menu bar stays, as a short bar (2119A) | small | - |
| 1965A | The feature desktop's programs show as small icons on that screen's menu bar; a click brings one to the front. Each kind's icon also shows on the menu bar of every screen, with its state (1989A, section 3n) | small | - |
| 1966D, 2277B | A web page can fill a feature desktop in Roda's own window, with Edge's web engine (WebView2), which is part of Windows. Where your own sign-ins and extensions matter, your browser's app window fills it instead (the page alone, in your everyday profile). Not in RodaPE | medium | - |
| 1967B, 1968A | A hardware page: Roda's own page of tiles with the readings you pick (a large number, a small graph, a colour as a limit comes near). Built from Ianitor's Hardware tool: thermal zones without a driver, and detailed sensors through LibreHardwareMonitorLib with the PawnIO driver, which is installed only when you press its button, read by a small helper with administrator rights. The same helper gives the action centre a real CPU temperature (1770) | medium | Ianitor's `owntools/ianitor-hardware.ps1` (ours, MIT); LibreHardwareMonitorLib (MPL-2.0) |
| 1969B | When a feature desktop's screen is unplugged, media is paused and its windows minimised, and other kinds move to the main screen. All go back when the screen returns | small | **Built** (code found 21 Dec 2026, main f6c2a891). A games room and a media room left with their screen and came back with it in a test VM with virtual screens, 25 Dec 2026; a media program now comes back to that screen and not to where Windows had it. Pausing what plays, and the other kinds, were not tried |
| 1970 | Do not disturb turns on by itself only when a program is truly full screen, not because media is playing (unchanged) | - | - |
| 1972A | Never on the last free screen; a PC with one screen uses a feature desktop on a virtual desktop (with 494) | small | - |
| 1973C | Small USB screens that Windows sees as a monitor (USB-C, DisplayLink, the long bar screens) can hold a feature desktop; its pages fit small and narrow screens | small | - |
| 2150B | The ready-made Media list is a fixed list, the same on every PC; a program that is not installed is greyed | small | - |
| 2151A | A program on a kind's list always opens on that kind's screen, wherever it was started; the screen you were on keeps the focus | small | - |
| 2152B, 2142A, 2143 | Each feature desktop has a bar of its own under the menu bar on its screen, always there: the desktop's menu, its state, its running programs and the layout buttons. No feature desktop puts icons on the menu bar, which stays the same on every screen | small | - |
| 2153B | In "one large with a strip", the strip runs down the right side, a sixth of the width | small | - |
| 2155A | One player sounding at a time covers only the media screen's own programs | small | - |
| 2156A | Site apps live in your default browser if it is Edge or Chrome, otherwise in Edge | small | - |
| 2157A | Nothing is started when Roda starts: the media screen shows a feature wallpaper of its own (still to be made) and one line | small | - |
| 2158C | Other people's apps first, desktop programs and site apps; Roda's own code only where nothing good exists or where it clearly saves resources. A player for local music and video comes later, tried first with the Pluteus player | - | Pluteus (ours, MIT) |
| 2159A | Roda places and guards the programs' own windows; it never takes another program's window into a frame of its own | - | - |
| 2160C | Kinds made only of data, and profiles, can be added from a file; Roda's own kinds are built in and switched on or off in Settings. Plug-ins with code come after Media and AI are compared, and run in a separate process | medium | GyroShell's plug-in loader (BSD-3), as for 910 |
| 2161B | The standard written up in the repository covers the profile format and a kind file (name, icon, default layout, list of profiles, the states it shows), with a version number in every file | small | - |
| 2162A | Kinds and profiles from others come as files; Roda shows what one will do and asks first. No catalogue yet | small | - |
| 2163A | The player that just started on the media screen takes the large place (the front in "one in front"), and the paused one goes to the strip, so the one you hear is the one you see and runs at full speed | small | - |
| 2164A | A feature screen always gets its short menu bar (Roda, tray, clock), also when "menu bar on all screens" is off | small | - |
| 2275B | A Web page desktop holds a list of pages, each in its own window; they show on its bar like programs, and the three layouts arrange them | small | - |
| 2276A | Each page has a tick, "My browser (my sign-ins and extensions)"; ticked, it opens in your default browser if it is Edge or Chrome, otherwise in Edge | small | - |
| 2278A | All of Roda's web pages share one sign-in store, kept apart from your browser's | small | - |
| 2279A | The bar shows the page names with the site's icon, and Back and Reload for the one in front; no address | small | - |
| 2280B | A link you click to another site opens in your browser; moves the site makes by itself, such as a sign-in, stay in the window | small | - |
| 2281A | A page that cannot be reached shows Roda's own quiet page with the reason and Try now, and tries again every 30 seconds | small | - |
| 2282B | Each page can be reloaded every 1, 5, 15 or 60 minutes (never by default), not while you are typing in it | small | - |
| 2283B | Pages are added and changed on the Settings page and from the bar's menu; the list starts empty | small | - |
| 2284A | Camera, microphone, location and notifications are asked for each site, remembered, and listed in Settings with Forget | small | - |
| 2285B | Downloads from a page in Roda's window open in your browser | small | - |

## 3n. Decided Yes: the AI desktop and one template for every kind (6 Dec 2026, cards 1975-1991)

An AI desktop is the fifth kind of feature desktop (3m). It works with any AI program through a client profile. Roda holds no AI account, password or API key, and sends nothing to an AI by itself: it puts things into the AI's window, and you press send. Whatever Roda writes into a program's settings is shown to you first. What the AI desktop got (three layouts, profiles, states on the menu bar, "Send to") is now the template for every kind (1987A-1991B).

Order of the work (1984B): session states and "Send to AI" come first, before the Machines menu (step 1 of 1942A), because they need no feature desktop. The AI screen itself comes with the other feature desktops in step 3, and Roda's MCP server after that.

Status (7 Dec 2026): built: the client profiles (nine shipped), the state command and Roda's listener for it, the "waiting for you" alert, the AI page in Roda's settings with Connect and Disconnect, "Send to AI" (the camera menu, Shift+Print Screen, and right-click in Places and on the desktop), and the AI desktop, before the Machines menu, which replaces the order in 1984B. A screen becomes the AI screen from its right-click menu; its second bar holds the AI menu, the session icons and the layout button; the strip shows live pictures of the windows behind it (cards 2144-2149). Since tried with real Claude Code sessions in Windows Terminal: a session now finds the terminal's own window, also when Windows hands a console over to Windows Terminal; the grid's short last row fills the whole width; a window that runs as administrator, which Roda cannot move, gets one action-centre note, and the AI windows stay in front of it while it is not in use; Windows Terminal's tab row is clipped away on the AI screen and comes back when the window leaves.

| Card | What | Size | Source |
|---|---|---|---|
| 1975B | The AI kind's ready-made list holds any AI: Claude first (the Claude app, claude.ai as a site app, Claude Code in a terminal), then ChatGPT, Copilot and Gemini (apps or site apps), LM Studio, Ollama's app, and terminals running an AI tool | small | - |
| 1976D, 1987A | Three layouts for every kind, picked for each feature desktop with a button on its menu bar: the one in front fills the screen; a grid of equal tiles; or one large with the others in a strip (click one to swap). Defaults: the one in front for a machine and a web page, one large with a strip for media and AI, a grid for hardware. "The one in front fills it" (1939C) is now one of the three | medium | - |
| 1977A, 1989A | Each feature desktop's icon shows its state on the menu bar of every screen: AI sessions working, waiting for you or done; media playing or paused, with the title, from Windows' media controls; machines starting, running or off; hardware a reading near its limit. Details on hover; a click brings it forward on its screen. "Waiting for you" is also an action-centre alert. Brings the now-playing part of 893 forward | medium | MediaFlyout (MIT), as for 893 |
| 1977A | AI sessions report their state through the AI program's own hooks (Claude Code's hooks, Codex CLI's notify) and one Roda command, for example `Roda.exe /ai-state <session> waiting`. Roda listens only for these state messages, not the whole developer channel. Programs without hooks show no state | small | - |
| 1978C | A "Connect" button for each AI program in Roda's settings ("Connect Claude Code") shows the exact change to the program's settings file first, keeps a copy of the file as it was, and adds only its own lines; "Disconnect" takes them out again. The lines are also shown with a Copy button, for doing it by hand | small | - |
| 1985C, 1988A | One profile format for every kind: a small file for each program in Roda's folder, saying how its windows are recognised (program file or app id), what it takes when something is sent to it (a pasted picture or a file path), and how it reports its state (its hook file and lines, or none). Each kind's list (1961C) is a list of profiles. Roda ships profiles for Claude Code, the Claude app, ChatGPT, Copilot, Gemini, Codex CLI, Gemini CLI, LM Studio and Ollama's app. The format and the state command are written up in the repository, so anyone can add a profile | small | - |
| 1979A | "Send to AI" in the screen grabber's camera menu (Crop an area, Window in front, Whole screen), and a key of its own for "crop and send" | small | - |
| 1980C, 1990A | "Send to" for every kind that can take the thing: files, links and dropped text, from the right-click menus in Places, on the desktop and in the app bar, and by dropping on a feature screen or on its icon on a menu bar. The profile says which program takes it. Pictures from the screen grabber go to AI only | small | - |
| 1981C, 1986A | A send lands in the session in front on the AI screen (without an AI desktop: the AI window used last). With Shift held, a list of open sessions to pick from; Roda's best guess, from the session's project folder and the grabbed window's title, comes first, marked "matches the window you grabbed". Roda never sends there by itself. Apps get a pasted picture; terminal tools get a file's path, the picture saved first in a folder shown in Roda's settings | small | - |
| 1982C | An MCP server of Roda's for users, for any MCP program, reading only at first: open windows and screens, action-centre alerts, hardware readings, what is playing. Never the clipboard or what is inside windows; Roda's settings warn that window titles can hold private things. Separate from the developer tools (1804A) and Roda.Mcp (1805A) | medium | - |
| 1991B | A feature desktop costs less than its programs side by side: programs behind the one in front, or in the strip, run in Windows' efficiency mode (low priority and power, never frozen; full speed when brought forward); one WebView2 engine for all of Roda's web pages, and media sites as site apps of one browser; one media player sounding at a time, the others paused; one sensor helper for the hardware page and the action centre. Resting the pointer on a desktop's mark shows its memory and processor use, its programs added up | medium | **Built** (found in the code, 11 Dec 2026): `src/Roda.FeatureDesktops/FeatureDesktopHost.Efficiency.cs`, `ProgramFigures.cs` |
| 2144A-2149A | The AI desktop as built: made from a screen's right-click menu (the Feature desktops settings page after the comparison with the media desktop); an "AI" menu at the left of its second bar (sessions, Send to AI, Layout, AI settings, Stop); live pictures in the strip; the strip down the side of a screen wider than 16:9, else along the bottom; the layout button opens the three layouts; one icon per session, then one for each AI window without one | medium | - |

## 3o. Decided Yes: Roda's own themes (6 Dec 2026, cards 1873-1892)

Roda has five themes of its own: Dark (the default), Light, Glass, Metal Light and Metal Dark. Cairo's old themes are gone. Until Ianitor pins a RodaPE built after this change, settings.json keeps the old names for Dark ("Default", or "Ianitor" in RodaPE) and Light ("Ianitor Light"), so Ianitor's scripts keep working.

| Card | What | Size | Note |
|---|---|---|---|
| 1873C | Cairo's Fade, Flat, Flat Accent, White and MiniMeow themes are deleted | small | Done 6 Dec |
| 1883B, 1884A | Ianitor becomes Dark and Ianitor Light becomes Light, both Roda's own. Dark is the default, and every theme is built on Roda's shape (boxed bar buttons, drawn icons, Calibri); Cairo's shape and "Default" leave the list | small | Done 6 Dec |
| 1885A | Glass: colours of its own, made to be seen through, starting at the Strong step | small | Done 6 Dec |
| 1886C | Metal Light (brushed aluminium) and Metal Dark (graphite) | small | Done 6 Dec |
| 1888A, 1889A | The menu bar's left-most button shows Roda's wheel and "Roda". RodaPE shows Ianitor's doorway and the name Ianitor writes in the setting MenuBrandText | small | Done 6 Dec |
| 2880A, 2881A, 2882A | The system menus (Roda, Programs, Places, Machines, Settings) take the same see-through step as the bars, with blur behind; the category boxes and other boxes in them stay solid (12 Dec 2026, page https://claude.ai/artifact/LPqY5KbfagYB3fkkNPwf5C; the owner: "2880A · 2881A · 2882A"). While the blur is on, a menu has no shadow: Windows blurs its whole pop-up window, margin included | small | Built 13 Dec. RodaPE stays solid |
| 1890B | Menu shadows on the desktop, none in RodaPE | small | Done 6 Dec |
| 1875B, 1876A | "Follow Windows' light/dark setting", with two lists: the theme when Windows is dark, and the theme when it is light. Roda follows Windows mode (the taskbar and Start) | small | Done 6 Dec. Not in RodaPE |
| 1877B | Windows' own parts in Roda (menus, title bars) switch between dark and light while Roda runs; where Windows cannot, the action centre asks you to restart Roda | small | Done 6 Dec |
| 1887C, 1892C | A light/dark switch, a button in the action centre and a line in Roda Settings, flips Windows mode and App mode together and takes Roda to the theme in the matching list. A "Windows colours..." link opens Windows' colour settings | small | Done 6 Dec. Not in RodaPE |
| 1878B, 1879B, 1880A, 1891B | See-through, with blur behind, on the menu bar, the action centre, the app bar and RodaBar: a setting from Off to Strong, kept for each theme (Glass starts at Strong, the others at Off). "Blur behind" moves under it on the General page | medium | Done 6 Dec. RodaPE stays solid |
| 1881A | Do not disturb is a sliding switch in the theme's colours | small | Done 6 Dec |

## 3p. Decided Yes: Roda's wheel wallpapers (6-7 Dec 2026, cards 1995-2002 and 2032-2035)

Three pictures of Roda's wheel, made by the owner with Gemini (ours to use): black (the wheel alone in a dark studio), dark barn (the barn by torchlight) and bright barn (the same barn by day, lined up with the dark one). Originals: `Roda_desktop_{black,dark,bright}.jpg`, 2752x1536, kept outside the repo. Tried on a test PC on 6 Dec: the dark barn looks good with Roda's bars. On 7 Dec two more, made with Nano Banana and lined up with the barns: dawn (cold blue, torch out; first tried as night and found too weak for it) and night (moonlight, torch out), `Roda_desktop_{dawn,night}.jpg` (outside the repo). The four barn pictures are the steps of one day (2032-2035 below), which changes 1995D's two-step switch and drops 1997A.

| Card | What | Size | Note |
|---|---|---|---|
| 1995D | One picture for each theme on Roda's wallpaper page (each can be changed): Dark and Glass the dark barn, Light and Metal Light the bright barn, Metal Dark the black. 496's sunset clock comes forward: "Switch at sunrise and sunset" changes Windows' light/dark setting, and with it the theme (1875B) and the picture, so the bars and the picture always match | medium | With 1850B. The clock is now four fixed shares, not sunrise and sunset (2032-2035) |
| 1996A | The black picture is Metal Dark's | - | - |
| 1997A | Sunrise and sunset worked out by Roda for a place picked from a list of towns (or typed as coordinates); no Windows location service, works offline. "At fixed times" is the other choice in the same list. Source: PowerToys LightSwitch (`LightSwitch\LightSwitchService\ThemeScheduler.cpp`, MIT) | small | Dropped 7 Dec by 2035A |
| 1998B | As the shell, the picture fades over about a minute; beside Explorer, Windows' own switch | small | **Built** (found in the code, 11 Dec 2026): `src/Roda.DynamicDesktop/Wallpaper/WheelWallpaperService.cs` |
| 1999A | All three in the installer, compressed first (about 1 to 1.5 MB each; the owner: "Remember to compress these before shipping") | small | - |
| 2000A | Beside Explorer: offered on the Welcome page, unticked; nothing changes unless ticked. As the shell: the wheel is the default, the Windows wallpaper one click away. The owner: the Welcome page and tour need a go-through of their own, little there is useful now | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2001A | New versions from Gemini at 4K, the wheel a little smaller, more room at the top, the bottom and the right, the torch flame whole, both barn pictures still lined up. Prompt: `gemini-prompt.md` in `roda-wallpaper` (outside the repo) | - | The owner makes them |
| 2002C | Roda draws its own stamp of information about the PC on the desktop (brought forward from Later, 1852), and W11PPI's info panel is switched off where Roda runs (its `InfoOverlay` task, or `enabled` in `%ProgramData%\W11PPI\overlay.json`). Why: W11PPI keeps its own copy of the wallpaper and redraws its panel every 10 minutes, so on 6 Dec it put its old picture back over the wheel. W11PPI's rows (`C:\ProgramData\W11PPI\Show-Info.ps1`) are the starting list; what the stamp shows and where it sits (it must not cover the wheel) go on a page when it is built. The owner first leaned to 2002A (Roda hands each picture to W11PPI), then chose C | medium | - |
| 2032 | The day cycle: four equal shares of six hours, each with its barn picture: dawn 04-10, day (bright barn) 10-16, evening (dark barn, torch lit) 16-22, night 22-04. Fixed clock times (the owner, 7 Dec, in chat) | small | Page `roda-daycycle` (outside the repo) |
| 2033A | The bars follow the picture: the light theme only in the day share; dark in night, dawn and evening | small | - |
| 2034A | Dark, Light, Glass and Metal Light follow the four barn pictures; Metal Dark keeps the black studio all day (1996A) | small | - |
| 2035A | No town list and no sun calculation: the four shares are the only clock (1997A dropped) | - | - |

## 3q. Decided Yes: the first run, instead of Cairo's tour (6 Dec 2026, cards 2003-2014)

The Welcome window and its four-page tour were Cairo's: Cairo's screenshots and texts, wrong for Roda in most places. All twelve proposals Yes. Review: `welcome-review.md` in `roda-welcome` (outside the repo). RodaPE keeps no first run (Ianitor writes `IsFirstRun = false`).

| Card | What | Size | Note |
|---|---|---|---|
| 2003, 2004, 2005, 2006 | The tour's three Cairo screenshots and its Menu Bar, Dynamic Desktop and Taskbar pages go. What is still true (the desktop's navigation bar, the overlay on Win+Shift+D) moves into "What is where" (2012) in Roda's words; Quick Launch, categorized windows and "Windows 10 Task View" are dropped (1621B, 906). New pictures are taken from a running Roda (Dark theme, the wheel wallpaper) | small | - |
| 2007 | No App Grabber at the end. The setup page has "Choose the programs in the Programs menu..." that opens it only when clicked | small | - |
| 2008 | A Skip (or Close) button on every page, and Esc closes; closing ends the first run, as Alt+F4 does (416) | small | - |
| 2009 | The language list stays, each incomplete language marked "(partly translated)", English the default. Bringing the tables up to date is a task of its own (909) | small | - |
| 2010 | One "Set up Roda" page instead of the tour, every line already at its default: language; theme with "Follow Windows' light/dark setting" (1875B) and "Switch at sunrise and sunset" with the town (1995D, 1997A; since 7 Dec the day cycle's four fixed shares instead, 2032-2035, no town); the wheel wallpaper, unticked beside Explorer (2000A); "Choose the programs..." (2007). Buttons: "Start using Roda" and "Show me what is where" | medium | - |
| 2011 | Two or three lines on the setup page: what Roda has changed in Windows (beside Explorer: Windows' taskbar; as the shell: Explorer) and the ways back (Exit Roda, "Start Explorer for this session", the uninstaller, 1859A) | small | - |
| 2012 | "What is where": one window with a picture of Roda's whole screen and a numbered label on each part, one line each (Roda menu, Programs, Places, Machines, stacks, action centre, launcher Alt+Space, app bar, RodaBar, the desktop's navigation bar and overlay, screen grabber). Opened from the setup page, from the Roda menu ("What is where...") and with `--tour` | medium | - |
| 2013 | A Keys part in the same window, read from the hotkey services that register them, so it cannot drift from the code | small | **Built** (found in the code, 11 Dec 2026): `src/Roda.Common/HotKeyManager.cs` |
| 2014 | On the first run Roda brings the Windows taskbar's pinned programs into the app bar's pins by itself (check first whether Cairo's import lives only in the App Grabber dialog), and the setup page says so in one line | small | - |

Answers while building (first-run session, branch `claude/first-run-2460c0`, 6 Dec 2026; page `roda-first-run` (outside the repo), all as recommended). Also decided in chat: the desktop's navigation bar is deleted, and with it browsing into folders on the desktop; a folder opened on the desktop opens in a window (the owner: "A - get it the hell out"). It is not in "What is where".

| Card | What | Size | Note |
|---|---|---|---|
| 2026A | On the first run Roda sorts the programs into the Programs menu by itself, with the App Grabber's list of known names; the rest under "Uncategorized" | small | Built, not committed |
| 2027A | A new language takes effect when "Start using Roda" is pressed: one restart at the end, not at the pick | small | Built, not committed |
| 2028A | "What is where" keeps its drawn picture in the theme's own colours (replaces 2003's screenshot for that window) | - | Built, not committed |
| 2029A | Keys another program holds stay in the Keys list, greyed, "(taken by another program)" | - | Built, not committed |
| 2030A | The Windows taskbar's pins are copied once: the first run writes the Programs list's file | small | Built, not committed |
| 2031B | The App Grabber goes (replaces 2007's "Choose the programs..."). Sorting is done in the Programs menu by right-clicking; a program installed later turns up by itself in a group "New" at the next start | small-medium | Built, not committed |

## 3r. Decided Yes: containers and the Linux desktop in WSL (6 Dec 2026, cards 1953-1959 and 2100-2104)

Containers join the Machines menu (3l): start, stop, logs and a shell. Each container opens on a feature desktop (3m) with its front end (its web page, or its screen) and its back end (a shell, its logs and its state). Roda shows the container programs that are on the PC and installs none (1944D). A Linux desktop in WSL is set up by a separate helper that you run yourself. Not in this step: starting a compose project as a group, building or pulling images.

| Card | What | Size | Source |
|---|---|---|---|
| 1953B | Roda reads whichever container programs are on the PC: Windows' own WSL containers (`wslc`), Docker (Docker Desktop, or the plain Docker engine in WSL), Podman and Kiri (added 16 Dec 2026, `INSPIRATION-VALUE.md` item 5) | small | Built 16 Dec 2026 without a library: the Docker Engine API over each program's named pipe (`dockerDesktopLinuxEngine`, `kiri`, `podman-machine-*`, `docker_engine` while dockerd runs), and the command lines' JSON for wslc and for Docker in a WSL distribution |
| 1954A | A "Containers" section in the Machines menu, after WSL. When more than one container program is on the PC, each line is tagged with the program that runs it | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1955C | Running containers show, with "Show stopped ones" at the end. The containers of one compose project are listed together under the project's name | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1956A | A container program that is not running shows as stopped, with "Start Docker Desktop" or "Start Podman" | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1957A | The first time Roda finds Docker Desktop, one action-centre alert says that it updates parts of itself in the background and where to turn that off. Roda changes nothing itself | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1958B | Containers in the menu come straight after the first Machines menu, before VirtualBox and VMware. Their front and back ends come with the feature desktops (step 3 of 1942A) | - | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 1959C | A container's back end: a shell and the live logs side by side, and a strip with its processor and memory use, ports, how long it has run, and Restart and Stop. The shell and logs run in Windows Terminal (1811B) | medium | - |
| 2100A | A container with a front end shows it large, with the back end in the strip; the layout button (1976D) swaps them. Roda finds the front end from the container's ports, and it can be changed for each container | medium | - |
| 2103C | A compose project opens together: its front end large and a tile for each back-end container, a stopped one with a Start button. Any of its containers can also be opened on its own | medium | - |
| 2101B | The Linux desktop helper, a program of its own that you run: it sets up a desktop and xrdp in a WSL distribution you have, or first makes a new distribution from Microsoft's WSL list, saying the download size before it starts. Every command is shown before it runs, in a terminal you can see, and you type the Linux password yourself | medium | - |
| 2104B | The helper offers Xfce (the default), KDE Plasma or MATE | small | - |
| 2102B | A WSL distribution with a desktop opens as that whole Linux desktop, in Roda's own remote desktop window (after step 2 of 1942A); one without opens as a terminal, where its Linux programs open too | small | - |

**Changes to the Containers box (chat, 23 Dec 2026; built the same day on branch `claude/containers-first-step`, drawn off the screen from a real reading, not yet used in a running Roda).** How it works: `ContainerLine.cs` and `MachinesPanelModel.ContainerLines`. How long one has been off is the container program's own words, so it is in whole hours, days, weeks or months. The web page is the likeliest port that answers when it is clicked; Edit sets another address. The alert waits a minute, so an update or a restart gives none; for an engine in a WSL distribution it only sees that the distribution stopped, not that the engine inside it did. The launcher says "Start ..." for a stopped container and starts it. An all-stopped project is one line behind "Show stopped ones". The owner wants "more a line of 'this machine has been off for ...'" than a warning: some containers are turned off on purpose, for example when one takes too much disk or network.

| Card | What | Size | Source |
|---|---|---|---|
| (chat) | A stopped container's line says how long it has been off, for example "off for 11 days". No alert for a single container | small | - |
| (chat) | A click never starts a stopped container: it opens the line's actions, with Start. This changes 1931A for containers; today a click starts it and opens its shell | small | 1931A |
| (chat) | A click on a running container opens its web page, where it has one; the shell moves to the line's actions. The address comes from its ports and can be changed for each container. Until 2100A it opens in the browser | small | 2100A |
| (chat) | One alert when a container program that was running is not running any more, and Roda did not stop it. No alert for each of its containers | small | 1936B |
| (chat) | No container in the band of running machines on top, pinned or not: "they will fill it". This changes 2924C and 2972B for containers; the band keeps the virtual machines and the WSL distributions | small | 2924C, 2972B |
| (chat) | The Containers box is one column with one line per compose project: a status light and the name. Green: all of it runs. Amber: part of it runs, with "3 of 4 running". Grey: off, with how long. A project with one container has no heading of its own. This changes 1955C; "Show stopped ones" stays | small | 1955C |
| (chat) | A click on a project with several containers opens its parts in place, each with its own light and without the project's name in front. The tag for the container program (1954A) and the "..." button leave the line; the right-click menu has Start, Stop, Restart, Logs, the shell and the program's name | small | 1954A |
| (chat) | Roda starts no container or container program by itself, removes no container and changes no restart policy | - | - |

**The Machines menu regrouped (chat, 23 Dec 2026; built the same day on branch `claude/containers-first-step`, drawn off the screen in all eight themes, not yet used in a running Roda).** The menu answered three questions at once. It is now in that order: what runs here (Virtual machines, Containers), where can I go (Other computers), and who is in here (the bars at the bottom). Code: `MachinesPanelModel.cs`, `Incoming.cs`, `MachinesPanel.cs`.

| Card | What | Size | Source |
|---|---|---|---|
| (chat) | No band of cards on top. What runs has Show on its own line, with the engine and how long it has run under the name; Stop is in its menu. A pinned machine is the first in its box. This replaces 2924C's and 2972B's band | small | 2924C, 2972B |
| (chat) | One box, Other computers, for Outgoing connections, File transfer and Tailscale: those this PC is connected to first (green light, how and for how long, Show), then those that can be reached (an empty ring: Tailscale says it is online), the saved ones Roda knows nothing about (no light), and the offline ones behind "Show offline ones". A window opened to a Tailscale computer that is not saved counts too. An SSH session has no Show: it sits in a tab of Windows Terminal | small | 2925B, 2926A |
| (chat) | The Incoming box is gone. At the bottom, outside what scrolls, is one bar for each service in use: "stack bars for different services connecting". Amber icon: it controls this PC or reaches its files (Remote Desktop, SSH, VNC, PowerShell, TailRemote, shared folders, FTP). Grey: containers and programs, with a number for each. While the menu is open the bars keep their order, a new one comes last and one that ends stays, dimmed. Five at most, then a number. With nobody connected, one quiet row | medium | 2934B |
| (chat) | "Details" on a bar opens "Connections into this PC", which also lists every device and what is open to others, and has the button for Remote Desktop's setup | small | 2573A |
| (chat) | One alert the first time a device reaches the shared folders or the FTP server, none after that for the same device; for devices on the internet one a day for each service | small | 1936B |
| (chat) | Tools is a button beside Edit, with a small amber mark when something needs mending | small | - |
| (chat) | No box has a colour of its own unless one is chosen in Settings: a colour that says nothing reads as one that does. This changes 2980A's defaults | small | 2980A |
| (chat) | Stop on a WSL distribution asks first when containers run in it, and says how many | small | - |

Limits: it is read from Windows' own TCP table, without administrator rights. So it does not know the user or the open files behind a shared folder, cannot disconnect anyone but a Remote Desktop session, does not see who uses a container of an engine inside a WSL distribution, and cannot tell whether a firewall or a router lets anyone in. A device has a name only from Tailscale or from its Remote Desktop session; otherwise its address shows.

**Open: containers on another PC (chat, 23 Dec 2026; no card, not designed).** The owner: "We should also allow for remote health monitoring for docker containers - ie. showing the state on a Roda that is not directly running the containers". The recommendation so far:

- The Roda on the PC that runs the containers shares their state: name, project, running or not, health, and how long it has been off. Another Roda shows it in the Containers box, marked with that PC's name.
- Read only at first: no Start, Stop, logs or shell from the other PC. Docker's own interface is never opened to the network, because access to it is close to administrator access.

To settle before it is a card:

- The channel. The same one as Roda's own chat between your machines (section 4) and Quadrum's Roda-to-Roda connection, or one of its own. How a PC is allowed to read another is the same question as there: pair once with a code, or trust the machines on the same Tailscale login.
- A PC that cannot be reached. Its last known state with its age ("server not reached for 12 minutes"), never shown as running.
- Nobody signed in on that PC. Roda does not run there then, so its containers' state is unknown even while they run.
- Whether the other Roda gives an alert when that PC or its container program goes down.

## 3s. Decided Yes: Roda's info stamp (6 Dec 2026, cards 2015-2025, for 2002C)

Roda draws its own stamp of facts about the PC on the desktop, and W11PPI's info panel steps aside where Roda does (2002C, section 3p). All eleven answers were the recommendation. Decision page: `roda-info-stamp` (outside the repo). Built on branch `claude/info-stamp-e765fa` (575c6ed); W11PPI's side is W11PPI commit 6f7d6de, installed on the test PC on 6 Dec.

| Card | What | Size | Note |
|---|---|---|---|
| 2015C | The rows are W11PPI's (`Show-Info.ps1`), in its order and words: domain or workgroup, signed in as, Windows, uptime, network (up to four), Tailscale, Remote Desktop, restart pending, memory, CPU, graphics, disks, plus a "Roda" row with the version. W11PPI's own rows (access guard, install passwords, patch window, unexpected restarts, disk errors, drive health) only where W11PPI's status file is there. No "Updated" row. Every kind can be ticked off on the settings page. Rule applied without a card (2015C: sensible without W11PPI): Remote Desktop off is red only where W11PPI set the PC up | medium | Done 6 Dec |
| 2016B | Values in yellow and red as on W11PPI's panel; a kind that turns red gives one action-centre alert, again only after it has cleared | small | Done 6 Dec |
| 2017D | Where: the picture's own spot (Roda's wheel pictures: the right edge, in the middle, over the wall between the torch and the jugs), or a spot picked on the settings page (four corners, right or left middle); always clear of the menu bar and the app bar | small | Done 6 Dec |
| 2018B | Roda's theme: the menu bar's colours at the theme's see-through step, Calibri, dark on the dark themes and light on the light ones; it follows the theme | small | Done 6 Dec |
| 2019A | Live, never burned into the picture. With Roda's desktop on, the stamp lies in Roda's desktop window under the icons (as the shell and beside Explorer); with Roda's desktop off, it has a small window of its own in Windows' desktop layer | medium | Done 6 Dec |
| 2020C | The main screen; other screens can be ticked on the settings page | small | Done 6 Dec |
| 2021B | Each row at its own pace: network, Tailscale and Remote Desktop at once when Windows reports a network change; uptime and memory each minute; the rest every 10 minutes and when the PC wakes up | small | Done 6 Dec |
| 2022C | On by default where W11PPI's panel was running, off elsewhere; decided once at the first start and kept in settings.json (`InfoStampOn`). The settings are in an "Information stamp" section on the Desktop page until the wallpaper page (1850B) is built | small | Done 6 Dec |
| 2023B | Right-click on the stamp: Copy all, Copy this row, Hide the stamp, Stamp settings. A left click goes to the desktop; an icon over the stamp keeps its own menu | small | Done 6 Dec |
| 2024B | In RodaPE too, with the network, Tailscale, memory, CPU, graphics and disk rows; off unless Ianitor writes `"InfoStampOn": true` in settings.json | small | Done 6 Dec. Tell Ianitor |
| 2025D | W11PPI's panel steps aside by itself, for each user: while the stamp is on, Roda keeps `%LOCALAPPDATA%\Roda\info-stamp.json` naming its running process, and W11PPI's `Show-Info.ps1` (changed in the W11PPI repo) draws nothing while that process runs, and puts its clean picture back once. It comes back by itself when Roda exits, the stamp is off, or Roda is removed. On a PC whose W11PPI is older, Roda offers to switch the panel's task off for the whole PC (administrator, `Roda.exe /w11ppi-panel off`, noted in `%ProgramData%\Roda\w11ppi-panel-off.txt`); "Give the panel back to W11PPI" on the settings page and Roda's uninstaller switch it on again | medium | Done 6 Dec. W11PPI's change needs a redeploy to reach existing PCs |

## 3t. Decided Yes: what the menu bar is for (7 Dec 2026, cards 1924-1929)

The menu bar's job (1924A): go somewhere, and see the state of things. The left side holds places to go (the Roda menu, Programs, Places, Machines, Settings, the stacks, the current desktop). The right side shows what is happening now (time, sound, network, battery, what is recording you, what is downloading). Work that takes longer goes into a menu, the box beneath the clock or the action centre; open windows stay in the app bar. Feature desktops' icons, states and programs are not on the menu bar; they go on a secondary bar under it, on each feature desktop's screen only, always there while it holds anything (2142A, 2143). A feature desktop's screen gets a short menu bar: the Roda menu, the clock and the tray, without Programs, Places or Machines (2119A). The machines desktop keeps Machines, which also stays on the main desktop (2120). Ordinary screens get neither. Survey of other systems' top bars: `survey.md`, beside the decision page in `roda-topbar` (both outside the repo).

| Card | What | Size | Source |
|---|---|---|---|
| - | The desktop build gets its Places menu back. The rename (22c0213) carried RodaPE's About menu into both builds in its place; 1930A, 1980C and 2012 assume Places. RodaPE keeps About | small | **Built** (found in the code, 11 Dec 2026): `src/Roda.MenuBar/MenuBar.Centre.cs` (`PlacesMenu`), `MenuBar.Items.cs` (`setupPlacesMenu`) |
| 1925A | The front program's name in bold after the left side, on the screen where that window is. A click opens a window menu: minimise, maximise, move to another screen or desktop, close. A tick in the menu bar items list (1900B), on by default | small | **Built** (found in the code, 11 Dec 2026): `src/Roda.MenuBar/FrontProgramMenu.cs` |
| 1926B | The in-use sign (935A) covers the microphone, the camera, location and, where Windows records it, screen capture. Where Windows does not record it, that line is left out and Roda's settings say so | small | - **Built**, see "Built, still to try". |
| 1927A | A Now Playing item from Windows' media controls, shown only while something plays or is paused: a note sign and the title (or the title on hover only, a tick); a click gives previous, play-pause, next and the player's name. A sixth movable item, on the bar or in the action centre (1761). Brings the now-playing part of 893 forward. It shows only on the menu bar of the screen where the playing program's window is; a minimised window counts for the screen it comes back on. A player with no window counts for the media desktop's screen, or the main screen when there is none. On the media desktop's screen it shows only on that desktop's secondary bar, not on the short menu bar there | small | MediaFlyout (MIT) |
| 1928A | When the right side does not fit, a » button holds what does not, starting from the far left of the right side's order (the tray first). The clock, the in-use sign and the action-centre button never go behind it; the left side and the stacks keep their room first | small | - |

Not on the bar: weather (1929).

## 3u. Decided Yes: the Settings menu (7 Dec 2026, cards 2040-2051)

A word menu "Settings" on the left of the menu bar, after Machines (2040A), with Windows Settings' own hierarchy and links: each page opens with its `ms-settings:` address (Microsoft's list: "Launch the Windows Settings app" on learn.microsoft.com). Desktop build only; RodaPE is unchanged (2050). Decision page: `settings.html` in `roda-topbar` (outside the repo).

| Card | What | Size | Source |
|---|---|---|---|
| 2041C | Windows' twelve categories in Windows' own order (Home, System, Bluetooth & devices, Network & internet, Personalisation, Apps, Accounts, Time & language, Gaming, Accessibility, Privacy & security, Windows Update), each a submenu of its pages; then Control Panel and Windows tools. Roda Settings stays in the Roda menu | medium | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2042B | Three levels where Windows has a link for a sub-page (System, Display, Night light); the page itself is the first line of its submenu. A page with no sub-pages stays a plain line | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2043C | A search line at the top of the menu filters every page by name and by Roda's own list of extra words; Enter opens the first. The smart search box (1923B) learns the same list | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2044A | Pages the PC lacks are hidden where Roda can tell: battery, touchpad, pen and touch, Wi-Fi, Bluetooth | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2045A | A Control Panel submenu: every applet this Windows has, A to Z, with "All Control Panel items" at the top | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2046A | A Windows tools submenu: the administrative tools this Windows has, A to Z (Computer Management, Device Manager, Disk Management, Services, Event Viewer, Task Scheduler, Registry Editor and others) | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2047A | Your own pins at the top: right-click a line, "Pin to top"; drag to order; right-click to unpin. A new install starts with Control Panel and Windows Update pinned | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2048A | On a new install, Windows Settings and Control Panel are unticked in the Roda menu (their ticks stay in the 1902B list; an existing install keeps what it has). Roda Settings stays | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2049A | Built now, before the VM test. While Roda is the logon shell and Windows Settings will not open, its categories are greyed with the reason (484); Control Panel and the tools work | - | - |
| 2051A | Windows' own category icons (Segoe Fluent Icons) at the top level, in the theme's highlight colour; the pages below are words only | small | **Built** (found in the code, 11 Dec 2026): files named under the table |

**The form changed on 14 Dec 2026** (section 3ar, "The Settings menu"): the categories are boxes side by side, not a list with fly-outs; the pins are a band of buttons. The cards below keep their meaning.

**Built** (found in the code, 11 Dec 2026), cards 2041C-2051A: `src/Roda.MenuBar/SettingsMenu.cs` and `SettingsMenuReader.cs`; `src/Roda.Common/WindowsSettings/` (`WindowsSettingsPages.cs`, `SettingsMenuRules.cs`, `SettingsPage.cs`); the tick in the Roda menu (2048A) in `src/Roda.Common/Settings.MenuBarClock.cs`; tests in `src/Roda.Settings.Tests/WindowsSettingsMenuTests.cs`. 2049A says so itself.

## 3v. Decided Yes: the action centre and the menu bar's pop-ups (7 Dec 2026, cards 2360-2363)

Decision page: `roda-menubar-look` (outside the repo). Built on 7 Dec in branch claude/menubar-look-fixes-c1fa9f
(with the owner's change requests of the same evening: the keyboard item in the action centre, no icons without a
function, no Windows tool buttons in the panel, the pin on the left, flat buttons, a small do-not-disturb button, the
power buttons with words and the user's picture).

| Card | What | Size | Source |
|---|---|---|---|
| 2360A | Everything opened from the menu bar's icons and from the action centre (the search box's results too) is exactly the action centre's width (380 px) and sits in its column: right edge to the screen edge, top under the menu bar | small | - |
| 2361A | While the action centre is open, Windows' own pop-up banners are off (Windows' setting "Show notification banners"), back on when it closes or Roda ends; the notifications still land in Windows' own list. Tried on a test PC on 7 Dec and taken out again: Windows does not apply that setting (NOC_GLOBAL_SETTING_TOASTS_ENABLED) while it runs, so a Claude toast still showed beside the open panel. Open: another way is needed | small | - |

### Near future

- 2361A, second half: Roda reads Windows' notifications and shows them as cards in the action centre (needs a package
  identity from the installer and "Notification access" allowed once).
- 2362A: Bluetooth and brightness in the action centre: Bluetooth on and off, and the paired devices to connect with
  one click; brightness as a slider for each screen, a laptop's own screen through Windows and external screens through
  their own controls (DDC/CI). Until then neither icon is shown. Sources: 892's PowerDisplay and twinkle-tray (above).

## 3w. Decided Yes: spyware checks, shared with Ianitor (9 Dec 2026, cards 2500-2505)

Both Roda and Ianitor were weak on spyware (the owner, 9 Dec 2026: "common weakness. Low or none anti-spyware protection"). One set of checks, the same code in both, in its own engine Spoke-Vigil (section 5), which covers more than spyware: Ianitor runs it offline on a switched-off Windows, Roda runs it live. It builds on Ianitor's Startup doctor and keeps its marks (Looks fine / Look at this / Suspicious) and plain-words reasons. ClamAV stays Ianitor's only engine (177A-184A).

| Card | What | Size | Source |
|---|---|---|---|
| 2500A | A list of known monitoring programs (keyloggers, "parental" or "employee" monitors, stalkerware), started now, for monitoring programs only, not adware. Each entry has a public source; none is made up. A match is "Suspicious", with the reason in plain words. Roda and Ianitor use the same list. This brings forward 184A's "later" for spyware only | medium | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2501B | A section of its own, "Ways into this PC", at the top of the results: remote-control programs (AnyDesk, TeamViewer, RustDesk, ScreenConnect and the like) and Windows' own doors (Remote Desktop on, an SSH server, Tailscale, open shares). A RustDesk that Roda set up itself is marked "Known" | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2502A | Added root certificates: every trusted root certificate that is not in Windows' own set, for the PC and for each user, marked "Look at this" with who issued it and when it was added. Offline and live | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2503C | Roda checks the PC it runs on in two ways: a watcher on the startup places that raises an action-centre alert when a new entry appears (Turn off, which can be undone, Keep, Show in folder), and a "Check this PC" command for the full check | medium | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2504A | Roda shows the PC's own virus protection: which antivirus, real-time on or off, how old its definitions are, as one action-centre line; an alert if it is turned off or the definitions are more than a week old | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2505A | A Roda window listing the programs with internet connections open now: program, where to (name and country where known), signed or not, with the same marks as the checks. Live only | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |

## 3x. Decided Yes: Spoke-Vigil (9 Dec 2026, cards 2506-2515)

| Card | What |
|---|---|
| 2506A | Sincere reads the sensors, Vigil judges: Vigil owns the limits and the plain-words warnings. The owner's addition: Vigil holds the mandate to interact with the user. Any other program that wants to do more than a toast message goes through Vigil |
| 2507A | Vigil starts ClamAV's `clamscan.exe` as its own program and reads the result; ClamAV is never built into Vigil. Vigil is version-agnostic, so the ClamAV line (1.4 LTS in Ianitor today, 75B) is Ianitor's choice |
| 2508A | Vigil is Apache-2.0, as Roda |
| 2509A | C#, self-contained .NET 10: `vigil.exe` plus a class library. The owner's addition: see section 4, code review and .NET 10 for Roda's older parts |
| 2510B | A command line with JSON out and exit codes (`vigil check --target <drive>` offline, `--live`), and Roda runs it for live checks too (in-process until 22 Dec 2026). Vigil reads; it never changes the target |
| Changed 22 Dec 2026 | A part of its own, no longer built into Roda (2670A, replaced). Roda loads none of Vigil's code: it starts `vigil.exe` and reads its JSON (`src/Roda.ActionCentre/VigilClient.cs`; the rules between the two are in Vigil's README). Roda's setup carries a starting copy beside Roda.exe; a newer Vigil from the Spokes page goes in `Spokes\Vigil` and is used when it is newer (`SpokeRecords.OrCarried`). What the Startup list reads as administrator is read with the starting copy only. The space map of "Free up space" is Roda's own code now (`SpaceMap.cs`), since vigil.exe never used it. Still open: Vigil's first GitHub release (`pack.ps1` makes the files) |
| 2511A | Repository Erlbon/Spoke-Vigil, private first (no GitHub Actions); public at its first real release, before Roda ships with it |
| 2512A | First build: the offline spyware checks 2500A, 2501B, 2502A with JSON and exit codes, tested on a fake offline Windows tree. Live parts (2503C) next |
| 2513A | Vigil is built on the laptop; wiring it into Ianitor (build, menu entry, VM round) is done on the desktop PC afterwards |
| 2514A | The Startup doctor's scanning is ported from PowerShell to C# in steps after the first build; the PowerShell doctor stays until Vigil does all it did. Its reversible "Turn off" (quarantine) stays in Ianitor's PowerShell |
| 2515A | The name stays: Spoke-Vigil, `vigil.exe`. A web search on 9 Dec 2026 found no active trademark for the bare word (the USPTO record for VIGIL, serial 76177547, is abandoned); similar names exist (Timesys Vigiles, VIGILON) and a self-hosted SIEM tool is called "Vigil". Not checked outside the US |
| Built 9 Dec 2026 | Live-only checks 2504A (virus protection state) and 2505A (programs with internet connections) are in Spoke-Vigil (PR 2, private repo). Vigil gives the programs and their signature state; the country of each address is not found (no address-to-country list). Still to build: Roda's own watcher and Check this PC (2503C), the Startup doctor port (2514A), the ClamAV runner (2507A), low storage space and overheating (no cards yet) |
| Decided 13 Dec 2026 | Low-disk alert (1769) split, keeping Vigil read-only (2510B): Vigil watches free space, judges thresholds, and offers buttons to tools we already have — **PEroxide** (`--live`, external GPL-3.0 BleachBit engine shared with Ianitor) for safe junk cleanup, and **Spoke-Generalmajor**'s existing `gdu`/`DiskSpace` map to see what fills a drive. SpaceSharp and Roomy were inspected and skipped under "Keep what we have first". Deduplication / similar-file finding (`czkawka_cli`, MIT external engine) belongs in **Spoke-Indago**, not Vigil |
| Decided 14 Dec 2026 (3070B-3074A) | The 13 Dec split's targets change: the owner, "Generalmajor is not the right tool to link to for cleaning up disks. We need another tool, something that uses peroxide". Both buttons of the low-disk alert open one Roda window, "Free up space on C:": PEroxide's items biggest first with PEroxide's own ticks (3070B, 3074A), Windows' administrator question only at Clean (3073B), and the biggest folders from Erlbon/gdu's lean export, read only (3071B: "We have a rebuild GDU that does that for us. Use that function instead."). A missing PEroxide or gdu is said, logged and fetched at once, with Stop (3072A; "if 'clean up space' cannot find peroxide, then it should tell the user/system so"). Both are on the Spokes list (drive:PEroxide, drive:gdu). Built in PR 251 (branch `claude/disk-alert-peroxide`); RodaPE keeps its old hand-off. The parts Roda fetches (published 14 Dec 2026 on the owner's yes): Erlbon/Ianitor's release `peroxide-2026-12-14` (Ianitor's first full release, so its "Latest"; the engine of tools-2026-12-05 with `--live`), and `gdu-win64.zip` with SHA256SUMS added to Erlbon/gdu's `ianitor-2026-12-09`. A Roda whose update check has read an older release's spokes.json has no peroxide or gdu on its list until a Roda release carries this one |

## 3y. Decided Yes: Tailscale in the network item; provider sign-in, calendars and tasks (9 Dec 2026, no cards yet)

The owner, 9 Dec 2026: "network gets tailscale /headscale support built in. Action centre clock/calendar gets task list
added", then "Ical support for the calendar. We need to offer to link to different providers", then "Add option to log
onto the major providers from our user page in the action bar". All four are on the list. The open questions in each
row are settled in the build thread, not on a decision page first (the owner, 9 Dec 2026: "defer to a build thread").

| What | Size | Note |
|---|---|---|
| Tailscale in the network item: Tailscale and headscale built in, beside Wi-Fi and Ethernet in the menu-bar and action-centre network item (486). Signed in or not, this PC's tailnet address, the other machines with their state, connect and disconnect, and sign in to a tailnet on tailscale.com or on your own headscale server (its address set in Roda) | medium | The info stamp already reads a Tailscale row (2015C, 2021B). Tailscale's client and headscale are both BSD-3, so ports are allowed with their notices. To decide: Roda drives Windows' own Tailscale client (its `tailscale.exe` command line and local service), or carries the network part itself as a Spoke (section 5); exit nodes, MagicDNS and Taildrop in the first build or later; in RodaPE too; the Machines menu reaching tailnet machines (3l) |
| Calendars in the action centre's clock: iCalendar (.ics) support, and an offer to link the calendar to a provider. Events show under the month view and as a mark on their day; a link is added, named, coloured and removed in the Clock group of Roda's settings | medium | Providers to offer: an .ics subscription address (any provider's "secret address", read only), CalDAV (iCloud, Fastmail, Nextcloud, many others; read and write), Google Calendar and Microsoft 365 / Outlook.com (each through its own sign-in and API). To decide: which providers in the first build; read only or also make events; how often to fetch, and offline use; where sign-in tokens are kept (Windows' credential store); reminders as action-centre alerts; an iCalendar library under MIT, BSD or Apache, or our own reader; whether a CalDAV link also brings its tasks (VTODO) to the task list below |
| Sign in to the major providers from the user page: the action centre's footer with the account picture and name (`PanelWindow.User.cs`) opens the identity store's page (3z): Google, Microsoft and Apple, plus CalDAV and other servers, each with Sign in or Sign out. The calendars and the task list above are its first users | small, on top of 3z | Every sign-in goes through the browser, Microsoft included; Windows' own account broker only as an option where Windows is already signed in with a Microsoft account (3z) |
| Google sign-in and calendars, built 24 Dec 2026. The owner, 24 Dec 2026: "Can we finally get OAUTH/ Google account login?"; told that Google opens its calendar to other programs but not browser sync or saved passwords, he chose "A: just me first": Roda registered with Google for his own account only, a public registration later as a project of its own | medium | Settled in the build thread (24 Dec 2026): the first build reads iCal addresses (https, and webcal fetched as https; plain http refused, since such an address is often a secret one) and Google Calendar, read only, every 15 minutes and 30 seconds after a failed try; what was read is kept in memory only; nothing logs an address, a token or an event. Repeating events through Ical.Net 5.2.4 (MIT). The Google login is kept in Spoke-Ego, not in Windows' credential store; Roda gets short-lived tokens only. Google's registration file is chosen in the You panel and kept in Ego, never in a repository (Google's policy forbids client secrets in a public repository); a later registration is chosen the same way, while no account is signed in. Code: `src/Roda.Clock/IcsCalendar.cs`, `src/Roda.MenuBarExtensions/OnlineCalendars.cs`, `src/Roda.ActionCentre/PanelWindow.Google.cs`; Spoke-Ego `docs/INTERFACE.md` section 4.5. Not built: CalDAV, Microsoft 365, reminders as alerts |
| A task list in the action centre's clock and calendar: tasks beside the month view, ticked off there, with a due date shown on its day | medium | Sits with the clock's box and menu (1909B-1922A, 2420B-2426B). To decide: Roda's own list kept on the PC, or tasks from somewhere else (Microsoft To Do, Outlook, CalDAV, a Markdown file); reminders as action-centre alerts; whether a task's day shows in the month view. **Built** (found in the code, 11 Dec 2026): `src/Roda.Clock/ClockTasks.cs`, `src/Roda.ActionCentre/PanelWindow.Tasks.cs`, tests in `src/Roda.Clock.Tests/ClockTaskTests.cs` |

## 3z. Decided Yes: the identity store and approvals, Spoke-Ego (9 Dec 2026, cards 3850A-3858A)

The owner, 9 Dec 2026: "I am imagining a central identity store, which can help approve other parts of the programs",
then, on Windows' account broker, "That is IF you signed into windows with an MS account. I rarely do, because i think
it should be optional, not mandatory", then "Keep in mind this is more far-reaching than a simple calendar. This
contains all kinds of identity accesses", and "yes, do that". The open questions are settled in the build thread.

One place that holds every identity Roda uses, decides which part of Roda may use which, asks the user when needed,
and keeps a log. No part of Roda signs in on its own or keeps its own secrets.

| What | Size | Note |
|---|---|---|
| What it holds: online accounts (Google, Microsoft, Apple, GitHub, and what the SoMe, media and Code desktops need); server and service logins (CalDAV, headscale and Tailscale, Proxmox and other machines in the Machines menu, 1946A; VNC, 1811B); SSH keys for machines and git; API keys | large | Every identity is optional: nothing in Roda needs an account, and Windows' own sign-in is never touched. Links to the user's own accounts, not a Roda account (Roda's web page lists "an account to sign in to" as not wanted) |
| Approvals with no account behind them: the MCP tools that act (1982C), an AI agent working inside a machine (1983A), administrator steps (the sensor helper, 1967B; Hyper-V access, 1935A) | medium | The same grants and log as for accounts |
| The store: secrets encrypted with the user's Windows login (Windows' credential store; the TPM where the PC has one). Never in `settings.json`, the logs or the control channel | medium | - |
| Grants: which part of Roda may use which identity, for what, and how it is approved: silently, ask once, ask every time, or Windows Hello (face, fingerprint or PIN) | medium | The store checks which program is asking (its file path and signature) before it answers |
| Use without handing over: where it can, the secret never leaves the store. SSH works as an agent (the store signs, the key stays in); online accounts give out short-lived tokens only, never the long-lived one | medium | - |
| A first client, Spoke-Garrio (16 Dec 2026, the owner: "We need the Spoke-Ego for secrets and credentials to do everything proper"): the chat engine takes account secrets and the history key over its pipe and holds them in memory only; Ego is to be the holder. Until Ego exists Roda holds them interim in Windows Credential Manager (`Roda.Common/Garrio`, built 16 Dec 2026, no UI). What Garrio needs from Ego is listed, not designed, in `docs/garrio-engine-contract.md`, section "Secrets and the history key" | small | Not built |
| Garrio's history key screen (3230A-3239B, answered 16 Dec 2026, every answer the page's recommendation): a "Chat history" tab in Settings with the state line and Make, Change and Forget buttons; windows to make a key (typed, or "Make one for me"; at least 10 characters; a tick that a lost key cannot be recovered), change it (old key typed; old archives stay closed), keep history unencrypted (warning and tick) and enter the right key; Forget asks once. Built 16 Dec 2026 (`SettingsHistoryKeyPanel.cs`, `HistoryKeyWindow.cs`, `HistoryKeyRules`, tests); not run live. Not attached until the SoMe room makes a `GarrioClient`: the status-panel alerts (`GarrioHistoryAlerts`) and the engine's own word on the key in the state line | small | Part built |
| The page: every identity, each part that used it and when, Sign in, Sign out and revoke. Opened from the user page in the action centre (3y) | medium | - |
| Sign-in: every online account through the provider's own page in the browser, Microsoft included. Windows' own account broker only as an option, offered only where Windows is already signed in with a Microsoft account; Roda never suggests adding one or "Use this account everywhere on your device" | small | Apple has no sign-in for other programs: iCloud and CalDAV use app-specific passwords. Google needs Roda registered and, for a public release, verified (calendar access counts as sensitive; unverified, users see a warning and at most 100 can sign in) |
| A program of its own, a Spoke (section 5): its own process, repository and licence, with a small fixed set of commands over Roda's local channel. Roda works without it; what needs it greys out | - | It is the most valuable target on the PC, so it stays apart from Roda's interface, whose crashes and bugs cannot reach the secrets. Spoke-Ego |

Stays as it is:
- No Windows passwords, ever: running a program as another user stays Windows' own prompt (3j, "Roda never sees it").
- Not a password manager for websites (Bitwarden and KeePass do that); a link to one may come later.
- Not in RodaPE: a rescue stick carries no accounts.

What it is not: a wall against harmful programs. Any program running as the user can read Windows' credential store;
the store keeps Roda's own parts to their grants and shows what was used.

Decisions it touches, for the build thread:
- 3n says the AI desktop holds "no AI account, password or API key". **Decided 19 Dec 2026 (3854A):** 3n is reopened so the Code/AI room may optionally store provider API keys in Spoke-Ego under grants (never required; local models still need no key).
- Tailscale and headscale (3y) and the Machines menu (3l) keep their logins in the store instead of each their own.

### 3z v1 boundaries (cards 3850A-3858A, answered 19 Dec 2026, every answer the recommendation)

| Card | Decision |
|---|---|
| 3850A | v1 builds only the network-free local vault + per-Spoke grants + Windows Hello + hash-chained audit log (serves Garrio, Quaero, Machines first; stays small enough for outside review). OAuth browser sign-in, SSH agent, backup and Helium come in later slices |
| 3851A | Encryption at rest in v1: per-secret AES-256-GCM wrapped by a DPAPI-protected master key (current user) + optional Windows Hello per grant; direct TPM sealing deferred until an encrypted recovery/backup path exists |
| 3852A | Caller verification in v1: named pipe locked to current user SID, verifying caller PID → executable path + SHA-256 hash against Roda's installed parts manifest; upgrades to `WinVerifyTrust` once release code signing lands (no "disable checks" dev switch) |
| 3853A | Non-account approvals (AI agents, MCP tools, admin steps) stay out of Spoke-Ego's vault core; a separate policy layer later shares the same UI conventions and audit log format |
| 3854A | Reopens 3n so the Code/AI room may optionally store provider API keys in Spoke-Ego under grants |
| 3855A | Automatic one-time migration (MSJW) from Roda's interim Windows Credential Manager secrets (Garrio, Quaero, Machines) into Ego on first connect: verify write, remove old entries, log the move |
| 3856A | Encrypted backup/export deferred to a later slice (off in v1; revisit before optional TPM sealing) |
| 3857A | Apache License 2.0 (matching Roda, Sincere, Vigil), distributed via Spoke Manager with `SHA256SUMS` and an About entry following `SPOKE-TEMPLATE.md` |
| 3858A | First-use approval prompt (*Allow once*, *Always allow for this program*, *Require Windows Hello*, *Deny*); secrets migrated from Roda's interim store auto-grant their owning Spoke so existing users are not nagged |
| 3860A | You / Spoke-Ego view opens inside the 320 DIP status panel (compact summary + quick Revoke) with an *Open full window...* button for full log and profile management |
| 3861A | Saved keys and logins grouped by program (Chat, Databases, Machines) with plain-English status (*Allowed*, *Windows Hello*, *Ask every time*, *Blocked*) and one-click Revoke/Change |
| 3862A | First-use approval prompt: small Roda window (`EgoApprovalWindow`) with 4 plain buttons (*Always allow*, *Allow once*, *Use Windows Hello*, *Deny*) |
| 3863A | Activity log shows plain-English lines with a quiet *Log intact* / *Log changed* badge (`audit.verify`); hashes stay hidden in *Details* |
| 3864A | Work / Personal colour-coded profiles (G10) with an optional *All · Personal · Work* filter strip; everything defaults to Personal |
| 3865A | When Spoke-Ego is not running, show a calm state card in the You view explaining Windows' built-in store is active, with one *Start Spoke-Ego* button (never an error popup) |

### 3z security (the owner, 9 Dec 2026: "We might need some security protocols and encryptions on this?", then "yes, please add")

Rule: no cryptography of our own. Every algorithm comes from Windows or .NET, or from a reviewed library below.

| Part | What | Note |
|---|---|---|
| What it guards against | A stolen or lost PC and a disk read elsewhere (encryption at rest); another Windows user on the PC (keys per user); a part of Roda going past its grant (checked on every call); someone at the PC while the user is away (Windows Hello again for sensitive grants). Harmful programs running as the user: slowed and logged, not stopped | Written down as a threat model in the repository before the build |
| Encryption at rest | One key per secret (AES-256-GCM), those keys wrapped by one master key; the master key protected by DPAPI (the user's Windows login) and, where the PC has a TPM, sealed in it, so a copied disk alone opens nothing. Sensitive items can need Windows Hello each time | No secret in plain text in files, logs, crash dumps or `settings.json`; secrets wiped from memory after use where .NET allows |
| The channel | A local named pipe only, never a network port, locked to the user. Every call: the calling process, its file path and its code signature are checked, then the grant. Each request carries a fresh random value and a time limit, so a caught request cannot be sent again | Needs Roda and every Spoke code-signed: open, for the release |
| Sign-in | OAuth 2.0 with PKCE in the browser, back to a local address that listens only during the sign-in; no client secret inside Roda. Only the access a grant needs, more asked for later. Parts get short-lived tokens; the long-lived one stays in Spoke-Ego, and Sign out also revokes it at the provider | - |
| SSH | Spoke-Ego answers as an SSH agent on the pipe Windows' own OpenSSH agent uses, so git and ssh work without ever seeing the key | Turned on by the user; Windows' own agent service off while it is |
| The log | Every use, each entry chained to the one before by a hash, so a changed or removed entry shows. Never a secret in it | - |
| Backup and a new PC | Off by default. On: an export encrypted with a passphrase of the user's (Argon2id). Without it: sign in again on the new PC | Open: offer a backup at all |
| Before release | Tests for the security parts, including attempts to break them; an outside review of Spoke-Ego, whose code stays small enough for one | - |

Helium and Spoke-Ego (the owner, 13 Dec 2026, when Helium joined the recommended programs, 3ae): "This is a better browser to offer our users than Chrome, and we can use that to build our ego integration connections". How Spoke-Ego's connections use Helium is not designed yet; it is settled when Spoke-Ego is planned.

### 3z: open source to use, and what we build ourselves

Licences as found on 9 Dec 2026 by listing, to be checked again in each repository before use. MIT, BSD, ISC and
Apache code can be used with its notice; GPL code only as ideas, unless Spoke-Ego takes a GPL licence of its own
(section 5 allows a Spoke its own licence).

| Need | Use | Licence | Build ourselves |
|---|---|---|---|
| AES-GCM, random numbers, hashes | .NET's `System.Security.Cryptography` (Windows CNG underneath) | MIT (.NET) | - |
| Master key under the Windows login | DPAPI through `System.Security.Cryptography.ProtectedData` | MIT (.NET) | - |
| Master key in the TPM | Windows' Platform Crypto Provider through CNG; Microsoft's TSS.MSR only if CNG falls short | Windows API; MIT | The thin layer that seals and opens the key |
| Windows Hello before a secret opens | Windows' `KeyCredentialManager` and `UserConsentVerifier` | Windows API | When to ask, per grant |
| Passphrase for a backup (Argon2id) | NSec (on libsodium) or Konscious.Security.Cryptography.Argon2 | MIT (libsodium ISC) | The export format |
| Microsoft sign-in in the browser | MSAL.NET (`Microsoft.Identity.Client`) with the system browser, not Windows' broker | MIT | - |
| Google sign-in | `Google.Apis.Auth` | Apache-2.0 | Roda's registration with Google |
| Other OAuth and OpenID providers | Duende `IdentityModel.OidcClient` | Apache-2.0 (check: Duende changed licences on some of its products) | - |
| Token cache encrypted on disk | MSAL's cache extensions (`Microsoft.Identity.Client.Extensions.Msal`) as a model | MIT | Our own store holds all tokens, not MSAL's cache |
| Talking over the pipe | StreamJsonRpc (JSON-RPC over the pipe) | MIT | The command set; the caller check (the pipe's client process id, then its signature through Windows' `WinVerifyTrust`) |
| SSH agent | SSH.NET for key formats; PuTTY's Pageant and Windows OpenSSH's agent as the protocol to answer | MIT; MIT; ideas only | The agent itself (a small protocol) |
| Code signing | SignPath Foundation (free code signing for open-source projects) or Azure Trusted Signing (paid) | service | The signing step in the release build |
| Threat model | OWASP Threat Dragon | Apache-2.0 | The model itself |
| Fuzz tests on the channel | SharpFuzz | MIT | The tests |
| A whole password store to learn from | KeePassXC (its database format, Windows Hello unlock, SSH agent) | GPL-3: ideas only | - |
| A secrets server | OpenBao (the open fork of HashiCorp Vault) | MPL-2.0 | Not used: made for servers, far more than one PC needs |
| Grants, approvals and their rules | No library fits a desktop shell | - | Ours: the grant model, the ask-once and Windows Hello rules, the hash-chained log, the page in the action centre |

## 3aa. Decided Yes: remote desktop, out of this PC and into it (9 Dec 2026, cards 2560-2579)

A review of remote desktop both ways against 3j, 3l and what is built (the owner, 9 Dec 2026: "Roda - remote desktop client/server - open a thread and look at the roadmap and gaps"). All nineteen answers on the page were the recommendation; 2579A (VNC) was decided in chat afterwards. Decision page: `roda-remote-desktop` (outside the repo). Most rows belong to Roda's own remote desktop window (step 2 of 1942A); where a row says so, it also reaches Remote Desktop Connection in step 1 through Roda's .rdp file (2114A). Licences checked on GitHub on 9 Dec 2026.

Out of this PC:

| Card | What | Size | Source |
|---|---|---|---|
| 2560A | Each session runs in its own process: a small program of Spoke-Quadrum (`quadrum.exe`, its own repository) that draws the session in a window that looks and behaves like Roda's, placed by the room. A session that crashes closes alone; Roda says the session ended and offers Reconnect. The Machines menu stays in Roda until Quadrum's first build, and is asked about again then | medium | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2561A | Roda's window holds Windows' own remote desktop control through Devolutions' MsRdpEx package, for the control only, without its hooking into mstsc | small | MsRdpEx (MIT, C#, net10.0-windows); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2562A | What travels with a session is chosen for each computer in "Edit remote computer": the clipboard (also files) and sound played here are on; the microphone, the camera, drives (picked one by one), printers, smart cards and USB devices are off. Written into Roda's .rdp file, so it works in step 1 too; Roda's own window reads the same choices | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2563A | Screens, for each computer: this screen (the default), all screens, or screens picked on a drawing of the screens. The picture follows the window's or room's size and the screen's scaling, also after a move to another screen | medium | - **Built**, see "Built, still to try". |
| 2564A | Windows keys (the Windows key, Alt+Tab, Win+D) go to the remote computer only while the session fills its screen or room. Ctrl+Alt+Home, or the pointer resting at a borderline, gives Roda back its keys and bars | small | - |
| 2565A | After a drop, Roda tries again quietly for two minutes over the last picture, with a strip "Reconnecting to (name)... try n" and Stop. Then one status panel alert with Reconnect (1936B); the room keeps the picture until it is closed | small | - |
| 2566A | Certificates: the first time, the certificate's name, issuer and fingerprint with "Trust this computer", remembered for that computer. A changed certificate stops the connection with a red screen that says what changed; only "Trust the new one" goes on. Network level authentication always; never the older sign-in | small | - |
| 2567A | Gateways are saved once and picked for each computer: an RD Gateway or an SSH jump host. SSH computers pass the jump host to ssh; for an RDP computer behind a jump host, Roda opens the tunnel with Windows' own ssh and connects through it. RD Gateway lines go into Roda's .rdp file, so step 1 has them too | medium | FreeRDP's gateway code (Apache-2.0) for Roda's own client; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2568A | Remote computers get a dot: when the Machines menu opens, Roda knocks once on each one's port (3389, 22 or its own); green if it answers, grey if not. Nothing runs in the background | small | - **Not built, overtaken by 3aq.** |
| 2569A | "Wake" in a remote computer's submenu (Wake-on-LAN). Roda learns the network card's address when it sees the computer on the local network, or it is typed in. Away from that network, Roda asks a computer you pick there (over SSH, for example one on the tailnet) to send the packet. A tick lets Connect wake the computer first | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2570A | "Look on this network" in the "Add a remote computer" window lists the names computers announce on the local network (mDNS, NetBIOS), only when it is clicked. No port scan | small | Zeroconf (MIT, C#) or net-mdns (MIT, C#); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2571A | "Save as .rdp file..." on a computer's right-click menu, never with a password; an .rdp file dropped on the Machines menu or opened in the Add window becomes a computer. Windows' own program keeps opening .rdp files from Explorer | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2572A | "Open its files" on an SSH computer opens the file program chosen for it (WinSCP, FileZilla or another already on the PC), as databases do (2121A). Roda installs none | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2579A | VNC (the owner, 9 Dec 2026: "We also need a discussion about VNC and other standards. When to add", answered in chat). Now: VNC computers in Roda's list of remote computers, a third kind beside Remote Desktop and SSH, each opening in the VNC viewer chosen for it that is already on the PC, as databases do (2121A); Roda installs none. Later, with QEMU and Proxmox (1945A, 1946A), whose consoles need it: Roda's own VNC session, a second kind of session in Quadrum's program (2560A) | small, then medium | MarcusW.VncClient (MIT, C#) for Roda's own session |
| 2580B | SPICE, the other console of QEMU and Proxmox, in chat: a Proxmox machine (1946A) and a QEMU machine on this PC (1945A) can also open in the SPICE viewer already on the PC; Roda installs none. For QEMU on this PC, SPICE is offered only when that QEMU build has it (Roda checks QEMU's own help for `-spice`); otherwise only VNC (2579A), which stays the default either way. Why the check: many Windows builds of QEMU have no SPICE, and where they do it has failed to open its sockets (QEMU issue 1426) and run slowly (SPICE issue 36, from 2019 and closed); found 9 Dec 2026, sources from 2019 to 2023; checked again the same day, see section 4 (2581A) | small | No client to port: spice-gtk and the SPICE server are LGPL-2.1 (by Debian's and openSUSE's packaging); the viewer's licence not found. **Built** (found in the code, 11 Dec 2026) for the QEMU part: 'Open in SPICE viewer' in `src/Roda.Machines/Qemu*.cs`. The Proxmox part is not built (listed under Decided, not built) |

Into this PC:

| Card | What | Size | Source |
|---|---|---|---|
| 2573A | While someone is connected in, a line in the status panel: who, from where (the Tailscale name where it is known) and since when, with Disconnect, and Sign out, which asks first (the other user's unsaved work is lost). "Connections into this PC..." shows a read-only history of connections and failed attempts for the last 30 days, from Windows' own event log. This fills in 1812C's alert | medium | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2574A | 1812C's setting: network level authentication always; only your own account at first, others added from a list; Windows' firewall rule for remote desktop limited to the local network and Tailscale (100.64.0.0/10), with "Anywhere" as a tick that warns | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2575D | A way in where Windows has none (Windows Home, RodaPE): FreeRDP's shadow server and RustDesk are tried side by side on a Windows Home VM, as the FreeRDP probe did for the client, and the choice is made after. RemoteViewing's VNC server (BSD, archived) and the GPL VNC servers are not in the probe | medium (the probe) | FreeRDP's shadow server (Apache-2.0, has a Windows part, untested); RustDesk (AGPL-3.0, only as an engine, section 5) |
| 2576A | Helping the person at another PC: "Help the signed-in user" in a remote computer's submenu, through Windows' own shadow mode (Remote Desktop Connection's `/shadow`) on a PC where you are an administrator. Watch, or take over, after the person there says yes | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2577B | RodaPE connects out: Roda's own FreeRDP client goes into RodaPE once it is built (WinPE has no Remote Desktop Connection). A way into RodaPE is asked again after the 2575D probe | small | Tell Ianitor |
| 2870A | The PC's screens in an incoming session (12 Dec 2026, page https://claude.ai/artifact/4gCT9DtCQq92wMd2N8tu2W; the owner: "I want them to have unique numbers, and it will only give me main. I can pick the others through the desktop chooser which I built into Roda. This is one of the reasons it was made"). A number in Roda is always one of Windows' virtual desktops (494, `DesktopService`); screens have no numbers and need none at the PC. When a session takes the screens away, the session opens on the main screen as it looks at the PC, and each missing screen becomes a desktop with the next free number, reached with the desktop button (2610C), its list, the wheel and the desktop keys as they are. Back at the PC the windows go back to their screens and those desktops are closed. To build: a note of which screen each window is on, kept while the screens are there; making the desktops and moving the windows when the screens fold, and back; a room whose screen is gone becomes a room on its own desktop (1972A) instead of falling to the main screen (1969B does that today). Widens 1812C. Not tried | large | - |
| 2871A | The desktop button's list in the session is rows, as the desktop list today: number, name, how many windows. The owner's addition: "Hover the live screens on the left on mouseover", read as: pointing at a row shows a live picture of that screen to the left of the list. Built 14 Dec 2026 (only in a remote session; seen in a remote session into a test VM 16 Dec 2026, one screen; not tried with several screens folded into desktops): Windows' own live pictures of the windows seen on that desktop, each where it is, over Windows' desktop, left of the list. A minimised window is not in the picture, as on the screen | medium | - |
| 3260A | Pointing at a window button on the bottom bar shows that window's live picture above it, with its title, program and state under it, in place of the text tip (answered 16 Dec 2026; page https://claude.ai/artifact/LzyvNqK73S6sASmvCFy66Y). Built 16 Dec 2026 (desktop build; RodaPE keeps the text), tried in a test VM, one screen | small | - |
| 3261A | The picture comes after half a second on a button, then follows the pointer from button to button. Built 16 Dec 2026 with 3260A, tried in a test VM | small | - |
| 2872 | Withdrawn, not answered: how the numbers work with several virtual desktops. The code had already settled it: the number is the desktop's, at the PC and in a session alike, and a missing screen takes the next free one (2870A) | - | - |
| 2873A | When the computer you connect from has several screens, the session still takes one and shows the PC's main screen; the PC's other screens are behind the button | small | - |

Spoke-Quadrum first slice & OpenUU reuse (13 Dec 2026, cards 2940–2945 — answered as `2910A–2915A` on decision page `roda-quadrum-slice1` outside the repo, renumbered +30 on merge with `main` because `2910–2937` were claimed by the Machines panel in section 3aq; all six answers were the recommendation):

| Card | What | Size | Source |
|---|---|---|---|
| 2940A | Slice 1 of `Spoke-Quadrum` (`Quadrum.exe`): live VNC sessions via `MarcusW.VncClient` (MIT) for QEMU (`2633A`) and VNC computers (`2579A`), plus OpenUU's MIT `openuu_win_media.cpp` (`quadrum_media.dll`) and `VideoDisplayRenderer` behind the shared display surface (verified with a local capture loopback). Zero Rust build in Slice 1; RDP (`MsRdpEx`, `2561A`) and LAN OpenUU followed in Slice 2 | medium | OpenUU (MIT), MarcusW.VncClient (MIT) |
| 2941A | Updates `2575D`: OpenUU's MIT Session-0 `SYSTEM` host replaces AGPL-3.0 RustDesk in the Windows Home VM probe against FreeRDP's shadow server (Apache-2.0); AGPL RustDesk is dropped unless both fail | medium | OpenUU (MIT), FreeRDP (Apache-2.0) |
| 2942A | OpenUU network defaults in Quadrum: LAN and Tailscale direct only by default; all hardcoded public coordination, relay, `n0` fallback, and third-party STUN endpoints are stripped. Self-hosted relay / browser client (`2578A`) is explicit opt-in by URL | small | - |
| 2943A | Quadrum viewer chrome: a 28 px thin Roda top bar (45° cut corners, double bottom hairline, raised sentence-case buttons `Send keys`, `Scale`, `Full screen`, `Disconnect`) always visible in windowed mode and auto-tucked in full screen (`Ctrl+Alt+Home` or top borderline reveals it, `2564A`). Metal Light and Dark themes | small | - |
| 2944A | Single-app seamless remote window identity: thin accent double top rule, flat machine badge beside the title, and per-app `AppUserModelID` for independent window-bar buttons | small | OpenUU (MIT) |
| 2945A | Reconnect overlay (`2565A`): last decoded frame kept dimmed (45% opacity) with a top cut-corner reconnect strip (`Reconnecting to <name>… try n` and `Stop`, then `Reconnect now`) before Roda posts its status-panel alert (`1936B`, `2560A`) | small | - |

TailRemote (13 Dec 2026, cards 3030-3031). TailRemote (github.com/LewisOrton/tailremote, AGPL-3.0) is a small remote desktop host for Windows, macOS and Arch Linux with Hyprland, built on Tailscale; its viewer is any web browser, at `https://<MagicDNS name>:7443`. It is a host, not a client, and Roda already has its own Roda-to-Roda host and client in Spoke-Quadrum, so it adds a way to reach other computers that run it. Being AGPL, its code is ideas only for Roda (section 5). It accepts no outside pull requests. The owner, 13 Dec 2026: "Do a, add b to the roadmap".

| Card | What | Size | Source |
|---|---|---|---|
| 3030A | A TailRemote line in the Machines panel. A saved TailRemote computer (Add, or a Tailscale peer's "Add as a TailRemote computer") and a peer's "Open with TailRemote" open TailRemote's page in the default browser: TailRemote's viewer is a browser page, and Roda runs a program with its own interface where one exists (13 Dec 2026). A short name is widened to the peer's MagicDNS name, which Tailscale's certificate is made for; port 7443 unless the address gives another. Roda carries none of TailRemote's code and never installs it. LAN mode, whose link carries a secret token, is refused, because Roda keeps no secrets. **Built** 13 Dec 2026: `MachineKind.TailRemote` (protocol `tailremote`), `ClientPrograms.TailRemoteLink` and `OpenTailRemote`, tests in `MachinesTests.cs` | small | - |
| 3031 | Later (section 4): ideas from TailRemote's Windows host for Quadrum's own host, written in our own C# | - | TailRemote (AGPL-3.0, ideas only) |

## 3ab. Decided Yes: the desktop button in the middle, and the status panel down the whole right side (10 Dec 2026, cards 2610-2616)

The owner, 10 Dec 2026: "Make the desktop button the centrepiece of the top line ... We are going to use the screen changes actively in Roda, so this needs to be vital", and the status panel to use "the entire height of the screen", with the menu bar's right side and the window bar's Window list and Show desktop moving into it. All six answers were the recommendation. Decision page: `roda-desktop-centre` (outside the repo). Measured on his laptop (1646 DIP wide at 175%): the left side of the menu bar ends at about 821 DIP, the screen's middle is 823, today's right side is about 326 DIP, and the window bar has about 1530 DIP for window buttons. Desktop build only; RodaPE keeps its bars.

| Card | What | Size | Source |
|---|---|---|---|
| 2610C | The desktop button in the middle of the menu bar: a 25 DIP coin with the number (15 DIP bold), the name beside it (14.5 DIP bold) in a rounded pill, one small dot for each other desktop on the side where it lies, and small arrows at the ends. A dot's tooltip names its desktop. Replaces the small pill at the end of the left side (1924A's "the current desktop" stays, in the middle) | small | - |
| 2611A | Click opens the desktop list as now; the mouse wheel over the button goes to the next or previous desktop; a dot or an arrow goes to that desktop. An overview of all desktops with pictures may be asked later as its own card | small | - |
| 2612B | The button sits at the screen's middle and never moves. The front program's name (1925A) moves to the button's right side. When the left side still does not fit (a larger scaling, more folders), its last folders fold into a » menu at the end of the left side | small | - |
| 2613A | The status panel runs the full height of the screen. The menu bar's right side becomes the panel's head (in the menu bar's line), the window bar's right end its foot (in the window bar's line); the menu bar and the window bar end where the column begins. Pinned, the window bar loses about 264 DIP | medium | - |
| 2614B | With the panel closed, the head stays at 380 DIP and keeps the tray button, the status icons, the clock, search and the panel button; the foot is only as wide as its three buttons (about 150 DIP). Open or pinned, the foot widens to 380 and the column is whole | medium | - |
| 2615A | The head stays 380 DIP. When it is full, moving another item to the menu bar (drag or right-click) is refused with "No room on the menu bar. Move something to the panel first." | small | - |
| 2616A | Every item on the menu bar's left side becomes an icon button, about 30 DIP, in a bordered box: the Roda menu, Programs, Places, Machines, Settings (a gear) and the folders (stacks). A folder button has a mark inside its folder (a page for Documents, an arrow for Downloads, the first letter for a folder of the user's own). A click opens the menu or the folder's list as now, the tooltip gives the name, and a file dropped on a folder button goes into the folder. The desktop button in the middle keeps its name (2610C), as does the front program's name beside it (2612B). On his laptop the left side then ends at about 255 DIP instead of 912. Corrected 10 Dec 2026: the first record (PR 86) said the menus keep their names, which was Claude's own addition, not his answer; his answer, from the mockup in chat, is that every item is a button ("a - I even corrected you on this!") | small | - |

The window bar's Switch, Window list and Show desktop go into the foot, Show desktop in the bottom-right corner (2613A, 2614B). 2616A was decided in chat, from a mockup on the same page.

**Built, slice 1 (10 Dec 2026, branch claude/desktop-centre-build; 2610C, 2611A, 2612B, 2616A):** the menu bar is three parts, two equal halves round the desktop button, so the button sits at the screen's middle whatever is on either side (`MenuBar.Centre.cs`). The button (`DesktopMenu.cs`, rules in `DesktopButtonLogic`): the coin with the number, the name in a rounded pill, one dot for each other desktop on its side (at most 8 a side, the nearest), an arrow at each end (dim at the ends of the row, where Windows does not wrap round either); a dot or an arrow goes there, the wheel goes next or previous, any other click opens the list. The front program's name is at the button's right. The left side is icon buttons (`BarIcons.cs`): the Roda menu's wheel, Programs, Places, Machines, Settings and the folders with a page, an arrow or a letter inside; the tooltip is the name; a file dropped on a folder button goes into the folder (moved on the same drive, copied from another, Shift moves, Ctrl copies; folders dropped there still join the bar); the folders that do not fit fold into a » menu. **Changed by the owner the same night after he saw it:** "the top icons needs more space. And they should be flat." So the buttons have no box at rest (the box of 2616A is gone; the frame shows under the pointer and while the menu is open, as 2590A) and 10 DIP between them. Not seen live: the » fold (the folder list could not be filled on the test PC). Decided afterwards and built 12 Dec 2026: 2680A, the setting that shows names beside the icon buttons (next paragraph).

**Built, slice 2 (10 Dec 2026, branch claude/desktop-centre-panel; 2613A, 2614B, 2615A):** the status panel is a column down the right side (`StatusColumn.cs` in Roda.Common holds the widths and the shared open or pinned state). The head is the menu bar's right side, 380 DIP always, with the panel's line on its left, and the bar's own parts end where it begins (`MenuBar.Centre.cs`). The foot is the window bar's right end (Switch, Window list, Show desktop, Show desktop in the corner): 150 DIP with the panel closed (icons only), 380 open or pinned (with their words); the window buttons end where it begins (`RodaBar.xaml`, `ApplyFoot`). The panel itself is the body between them, as before. A move to the menu bar that does not fit (drag, right-click, or the Settings list) is refused with "No room on the menu bar. Move something to the panel first." (`ActionCentreHost.MoveObject`; an item counts 36 DIP). Only on a full bar with a free right edge and the action centre on; a short bar and a feature desktop's bar have no column. Open or pinned widens the foot on every screen's bar, not only the one the panel is on. RodaPE keeps its bars. Not seen live: the refusal message and the pinned state (the logic is tested); the open and closed states and the head's line were.

**3890C, decided and built 20 Dec 2026:** the open status panel starts under the menu bar. On a narrow screen with the panels swapped to the left, the open panel covered the bar's buttons (about 12 px left at 1024x768). Now the panel's window is cut off above the bar's lower edge and the bar keeps clear of the time at the corner only, open or closed, on either side; this replaces 3120B's strip across the open panel. With the bar at the bottom or hiding itself, the panel covers the bar's end as before. Names on the left buttons (2680A) give way to icons alone when they do not fit. **Changed 21 Dec 2026 (the owner):** while the panel is open, the time's plate is as wide as the panel (380) and the bar ends at it; on a screen under 1760 DIP wide the plate keeps the time's width, as in 3890C.

Later change (the owner, 10 Dec 2026: "Note that you might need a later change - Have the option to show the icon names in the top bar"). **2680A, decided 12 Dec 2026 (the owner: "The setting would have been A, but B is the default"):** a setting that shows the names beside the icon buttons on the menu bar, off by default (icons only, the name in the tooltip, as 2616A). It applies to the five fixed buttons: the Roda menu, Programs, Places, Machines and Settings. **Built 12 Dec 2026 (PR #182, `f25889c`):** `Settings.ShowMenuBarButtonNames`, Settings > Menu bar > Appearance, desktop build only; a change applies at once (`BarIcons.ShowName`). Tried live: off, icons only; on, the five names beside the icons in Norwegian. Not seen: the tick in the Settings window itself, and a very narrow screen where five named buttons might clip. The folder and drive buttons are gone from the desktop menu bar since PR #160 (c4d79b8d), so they are not part of it.

## 3ac. Decided Yes: the Spoke Manager (10 Dec 2026, cards 2620-2630)

The owner, 10 Dec 2026: "We need a Spoke Manager - for managing and downloading extra components". All answers were the recommendation except 2620, where he chose C over B. Decision page: `roda-spoke-manager` (outside the repo). A **part** is anything the manager can add: a Spoke, one of Roda's own optional pieces, or an outside program we build ourselves.

| Card | What | Size | Note |
|---|---|---|---|
| 2620C | The manager handles Spokes, Roda's own optional pieces (wallpapers, languages, later themes) and outside programs we build ourselves, such as our QEMU build. Roda's setup carries only the core. The owner: "I think we need to include the stuff we are building in our repos, if we want them to be used. for 1945A, I never thought WE would be building our own Roda", then "yes, Roda meant QEMU". This changes 1945A (section 4): Roda may install a QEMU build of our own through the manager | - | Changes 1945A |
| 2621A | A page "Spokes" in Roda settings, also opened from a "Spokes..." item in the Roda menu. One row per part: name, what it does, state (installed with its version, update ready, not installed with its size, not released yet) and Add, Update or Remove. Each name opens a short page: version, size, licence, repository, what in Roda needs it | medium | - |
| 2622A | Spokes come only through the manager. The setup carries Roda alone. Section 5, point 4 now says so | - | Changes section 5, point 4 |
| 2623B | A list file, `spokes.json`, put up with every Roda release: names, repositories, which Roda versions each part fits. Versions and files come from each part's own GitHub releases, checked with its SHA256SUMS and GitHub's fingerprint, as Roda's own update is (2319A). A new Spoke needs only a new list file. A part in a private repository shows as "not released yet" | small | - |
| 2624A | One "Check for updates" covers Roda and every installed part; the answer lists them all, with "Update all" or one at a time. Nothing runs by itself (411, extended to the parts) | small | - |
| 2625B | **Folder overridden by 2771B (12 Dec 2026): Spokes go in `<Roda folder>\Spokes\<Name>`.** One copy per PC. Each Spoke has its own folder (`%LOCALAPPDATA%\Programs\Spoke-<Name>`) and records where it is in the registry; Roda finds it whether its own setup or the manager put it there (2540B). Removing Roda leaves the Spokes, and Roda's uninstaller asks about them | medium | - |
| 2626A | Each part's release says which channel versions it speaks. The manager offers only a version that fits this Roda; one that needs a newer Roda shows "Needs a newer Roda", with Roda's update beside it | small | - |
| 2627A | Until code signing exists, the same checks as Roda's own update (SHA256SUMS and GitHub's fingerprint). Once it exists, the manager also checks the signature and refuses an unsigned file | small | - |
| 2628A | A greyed item says which Spoke it needs and carries "Get it...", which opens the manager at that Spoke. Nothing is downloaded until Add is pressed | small | - |
| 2629A | No manager in RodaPE. The Spokes it needs are built into the stick (as Vigil is for Ianitor); the Spokes page shows what is on the stick, read-only | small | - |
| 2630A | Remove takes the program away and keeps its settings and data; a tick "Also remove its settings and data", unticked, takes those too | small | 2630 is used twice: the QEMU machines decisions (section 4) have a 2630A of their own |

Every Spoke repository needs GitHub releases with a SHA256SUMS file for the manager to use it (2623B). Spoke-Capio has none yet, and Spoke-Vigil is private until its first real release (2511A).

Decided the same day in another thread (section 4, QEMU machines): Roda offers "Get Roda's QEMU" the first time a QEMU machine is made and keeps it in C:\Roda\QEMU (2630A, 2642B there). That QEMU build is a part of the kind 2620C names. How the two meet (whether "Get Roda's QEMU" goes through the Spoke Manager, and where outside programs we build are kept) is to settle when the manager is built. Settled by 2671A below.

The first slice (10 Dec 2026, cards 2670-2672; decision page `roda-spoke-manager-slice1`, outside the repo; all answers were the recommendation). The slice holds the Spokes page and its Roda menu item (2621A), `spokes.json` (2623B), Add, Update and Remove (2630A), versions that fit (2626A) and the one "Check for updates" (2624A). One shared piece of code fetches and checks a release for Roda's own update, "Get Roda's QEMU" and the manager. Later slices: "Get it..." on every greyed item (2628A), Spokes installed on their own (2625B), the signature check (2627A).

| Card | What | Size | Note |
|---|---|---|---|
| 2670A | **Replaced 22 Dec 2026** (the owner: "Let us look at all the components, and not let any of them be built-in"): each Spoke becomes a part of its own, Indago first (3aj), then Vigil (3x), then Otium (3ao), then Fanum, then Capio (3ae, 23 Dec 2026): none is built in any more, and the "built in" kind is gone from the list. As it was: Spokes that Roda carries inside itself (Spoke-Capio, 3ae; Spoke-Vigil, 2508A and 2510B) stay built in. The Spokes page lists them as "Built into Roda", updated with Roda itself, with no Add or Remove. 2622A holds for separate Spokes. The owner: "Both are system essentials. Capio is what we use to get the rest, right?" | - | - |
| - | Asked in chat after 2670A (10 Dec 2026): our own parts keep coming from their GitHub releases through the Spoke Manager (2623B); Spoke-Capio gets other people's programs from Pinget, winget and Chocolatey. Not through Capio and winget (2623C), which would make every release wait for Microsoft's review. The owner: "Keep as is" | - | - |
| 2671A | QEMU is a part on the Spokes page. "Get Roda's QEMU..." stays in the Machines menu and QEMU settings and opens the Spokes page at QEMU, as "Get it..." does (2628A). One download path; QEMU stays in C:\Roda\QEMU (2642B), and its updates come with the one "Check for updates" | small | - |
| 2672C | The slice moves two real parts: Roda's wallpapers leave the setup and become a part on Roda's own release (the first run's wallpaper question, 2000A, then offers "Get Roda's wallpapers" first; an existing install keeps the ones it has), and QEMU, once Erlbon/qemu has a release | medium | - |

Built (10 Dec 2026, branch `claude/spoke-manager-build`): the first slice as decided above.

- One shared piece finds, downloads and checks a release: `ReleaseRules` and `ReleaseFetch` in `src/Roda.Common/Updates`. Roda's own update (`RodaUpdater`), the Spoke Manager and "Get Roda's Aesop Fenestra" all use it. `QemuRelease` is gone: Roda's QEMU comes through the manager.
- `spokes.json` (format 1, described at the top of `src/Roda.Common/Spokes/SpokeList.cs`): id, name, about, kind (builtin, roda, program, spoke), repository, asset (a zip, `*` for any run of characters), folder, check file, optional data folder, licence, neededBy, minRoda and maxRoda. A folder is one name in a known place: `roda:` next to Roda.exe, `drive:` in C:\Roda, `programs:Spoke-<name>` in %LOCALAPPDATA%\Programs. The data folder (2630A's tick) can only be `data:Spoke-<name>`, so the tick never reaches Roda's own settings. A copy is built into Roda; the copy on the latest Roda release is used once a check has read it.
- A part's channel versions (2626A): the part's release may carry `part.json`, `{"channels": [1], "minRoda": "0.4.770"}`. This Roda speaks channel 1. Without `part.json` a release fits every Roda the list allows.
- The Spokes page in Settings, before Updates, and "Spokes..." in the Roda menu. Each name opens a short page: version, size, licence, folder, repository and what needs it. Add and Update ask once, with the size. Remove asks, with the "Also remove its settings and data" tick when the part has a data folder of its own; for Garrio, whose folder is libpurple's, it says where the saved chats stay and has no tick. Installed parts are recorded in %LOCALAPPDATA%\Roda\parts-installed.json. A part that came another way (the setup's wallpapers, a QEMU fetched before the manager) shows as installed with no version, and no update is offered for it.
- The Updates page's "Check for updates" covers Roda and every part. It lists updates, parts held back by "needs a newer Roda" and failed look-ups, with Update per part and "Update all" (parts first, then Roda). The Spokes page has a button for the same check.
- QEMU: "Get Roda's QEMU..." in QEMU settings opens the Spokes page at QEMU; QEMU settings shows the change at once. QEMU now needs a SHA256SUMS file on its release, like every part.
- Wallpapers: no longer in the publish folder, so not in the setup or the zip; they stay in a build folder. `Installer/Make-PartFiles.ps1` makes `spokes.json` and `Roda-wallpapers.zip` for each release and prints their SHA256SUMS lines. Both go up with the release and must be listed in its SHA256SUMS.txt. The GitHub build keeps them as an artifact. The setup page offers "Get Roda's wallpapers" when they are missing; an update leaves pictures an older setup put there.
- RodaPE: the page lists the parts read-only, with no buttons and no check.
- Until a release carries them, the page shows the wallpapers and QEMU as "Not released yet".

The second slice (11 Dec 2026, cards 2673-2677; decision page `roda-spoke-slice2`, outside the repo; all answers were the recommendation). It builds 2625B, 2627A and 2628A. Applied without a card: the wheel picture's "missing" line on Settings, Desktop and the "no QEMU yet" messages in the Machines windows get "Get it..." (2628A); RodaPE shows no "Get it...", since nothing can be added there (2629A).

| Card | What | Size | Note |
|---|---|---|---|
| 2673A | A Spoke's registry record is `HKCU\Software\Spokes\<Name>` (Folder, Version, PutBy: its own setup or Roda), under the family's name with no maker's name in it. Roda's own key (`HKCU\Software\Roda`) is deleted with Roda, so the records cannot sit there | small | - |
| 2674A | Roda's uninstaller asks one question, only when something is listed: everything the manager added outside Roda's folder (Spokes and parts such as Roda's QEMU in C:\Roda\QEMU). Yes removes their program folders and records; their settings and data stay. No is the default. A Spoke installed by its own setup is not listed | small | - |
| 2675A | The signature check is switched on per part in `spokes.json`: a part gets `"signer"` (the name on its certificate) once its releases are signed. From then on the manager refuses an unsigned or wrongly signed .exe or .dll for that part. Parts without it keep the two checks. A new list file turns it on; no new Roda is needed. Roda's own setup update is not part of it | small | - |
| 2676B | Machines menu with neither QEMU nor Hyper-V: the group's items stay hidden; one greyed line "Machines need Roda's QEMU or Hyper-V" and "Get Roda's QEMU..." (opens the Spokes page at QEMU) show in their place | small | - |
| 2677A | Aesop Fenestra becomes a part, as QEMU did (2671A): a row on the Spokes page, updates with the one "Check for updates", and "Get Roda's Aesop Fenestra..." opens the Spokes page at Aesop Fenestra | small | - |

Built (11 Dec 2026, branch `claude/spoke-manager-slice2`): the second slice as decided.
- Records (2625B, 2673A): Add and Update of a Spoke write `HKCU\Software\Spokes\<Name>` (Folder, Version, PutBy "Roda"); Remove deletes it. Roda finds a Spoke by its record first, then by `%LOCALAPPDATA%\Programs\Spoke-<Name>`. A Spoke whose record says another PutBy (its own setup) shows "Installed by its own setup", with no Update and no Remove: its own setup does both.
- The uninstaller (2674A): the manager keeps `%LOCALAPPDATA%\Roda\parts-outside.txt` (UTF-16LE; `name=`, `folder=`, `record=` lines) beside parts-installed.json, written on every Add, Update and Remove. Roda's uninstaller reads it and asks once, only when something can be removed; No is the default and the answer of a silent uninstall. What is in the Roda folder is offered by the uninstaller's page (2778A), so the question names, and Yes removes, only a Spoke left outside it at `%LOCALAPPDATA%\Programs\Spoke-<name>` (13 Dec 2026); the list is a file the user can write, so nothing else is removed. A Spoke's record goes only with its folder, and the manager's record files stay while a listed folder does; settings and data stay.
- The signature check (2627A, 2675A): `spokes.json` takes an optional `"signer"`. For such a part every .exe and .dll in the unpacked package must pass WinVerifyTrust (no network revocation look-up) and carry that name on its certificate, after the SHA256SUMS and fingerprint checks and before anything is moved into place; otherwise it is refused and the download deleted. No part has a signer yet.
- "Get it..." (2628A, 2676B): the Machines menu with neither QEMU nor Hyper-V shows "Machines need Roda's QEMU or Hyper-V" and "Get Roda's QEMU..."; the wheel picture's "missing" line in Settings, the new machine window's "no QEMU yet" line and the "no QEMU" alert carry "Get it...". None of it in RodaPE (2629A).
- Aesop Fenestra (2677A): a fourth row in `spokes.json` (Erlbon/aesop-fenestra, `*win64*.zip`, `drive:AesopFenestra`, check file aesopfenestra.exe). "Get Roda's Aesop Fenestra..." opens the Spokes page at it, the Android room reads Aesop Fenestra again when the part changes, and the room's own download code is gone. Erlbon/aesop-fenestra has no release yet: its first one needs a `*win64*.zip` and a SHA256SUMS file.

The third slice (16 Dec 2026, cards 3250-3254; decision page `spoke-manager-garrio`, outside the repo; answered 3250B 3251A 3252A 3253A 3254 Keep as is, every one the recommendation, relayed by another session). Garrio, the first private and GPL Spoke through the manager. The manager itself was not rebuilt.

| Card | What | Size | Note |
|---|---|---|---|
| 3250B | Spoke-Garrio stays a private repository. Each release is published on a small public repository of its own, `Erlbon/Spoke-Garrio-releases`, with the zip (`Spoke-Garrio-<version>-win-x64.zip`), SHA256SUMS, `part.json` and a source zip, as QEMU and PEroxide do. That is how the GPL-2.0-or-later source is given with the program; Roda stays Apache 2.0 and never links or carries it | - | The releases repository is not created yet |
| 3251A | "Get Spoke-Garrio..." (the part's name, as "Get Spoke-Quadrum...") is an enabled line under the greyed SoMe line of the Roda menu. It opens the Spokes page at Garrio and starts the Add: one question with the size, then download and checks | small | - |
| 3252A | The Garrio row and the button are in Roda now. Until the first release the Add ends at "it is not released yet" (the releases repository does not exist, so GitHub answers "no release"). The first release needs no new Roda | small | - |
| 3253A | Update and Remove of a part whose program may be running ask first: "Garrio is running... Stop it and continue?" On yes the Roda client is ended, Garrio gets `quit` over a connection of its own, and nothing starts again until SoMe is opened. Built for Garrio only | small | - |
| 3254 | Keep as is: only the list's parts; a new Spoke is a line in `spokes.json` on a Roda release. "Add from a GitHub address..." was offered (B) and not chosen | - | - |

Built (16 Dec 2026, branch `claude/spoke-manager-9f0f24`): the row `garrio` in `spokes.json` (kind spoke, folder `programs:Spoke-Garrio` = `Spokes\Garrio`, check file `garrio-host.exe`); `IRodaCommandGreyed.GetPartId` and the extra menu line in `MenuBar.xaml.cs` (not in RodaPE, where parts are read-only); the SoMe line greys and un-greys when the manager adds or removes the part; `GarrioClient.QuitEngineAsync`, `SomeRoomHost.StopForChangeAsync` and the hooks `SpokeManager.RunningQuestion` and `StopRunning`; tests in `GarrioPartTests` (the row, when the line shows, quit against a fake pipe). Not run live: no release exists, so the real Add, and the real `quit` against `garrio-host.exe`, are untried. Left for the owner: create `Erlbon/Spoke-Garrio-releases`, and make Spoke-Garrio's release step produce the four files above (its `part.json` as `{"channels": [1], "minRoda": "<this Roda's version>"}`).

## 3ad. Decided Yes: the left bar as a room manager, Android apps its first room (10 Dec 2026, cards 2650-2669)

The owner, 10 Dec 2026, on Android apps in the program panel: "I think we might have to have the option to let several different things open in that left bar. So this will become more like a room manager for android apps, using our version of winedroid as an engine", and "we also have to adjust the width of the left bar to what we need for android". Aesop Fenestra (Erlbon/aesop-fenestra) is an outside engine by section 5's rules: its own exe and repository, talked to from outside, and Roda works without it. All answers were the recommendation except 2654, where he chose B over A. Decision page: `roda-android-apps` (outside the repo). Only the Android room is built now; other rooms come later.

| Card | What | Size | Note |
|---|---|---|---|
| 2662A | A row of tabs at the top of the program panel: Programs, Android, and one per later room. The panel remembers the last tab. With only Programs there is no tab row. **The Android room copies Android's own app drawer**: a grid of app icons with the name in small text beneath each one, not icons with text beside them. The owner: "In Android, we want all icons, and small text beneath, not icons and text on the right side", then "Really, copy the menu system from Android. Do not use that mockup" (the page's mockup showed rows) | medium | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2663A | The left bar's parts are called rooms: "the Android room". 2530A widens: a room can also sit in the left bar | - | Widens 2530A. **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2664C | A running Android app is docked in the left bar by default: the bar widens and the app shows inside it, one docked app at a time; starting another swaps it in, and the first keeps running and comes back from the window bar. "Open in its own window" on the app's right-click menu, remembered per app, lets several apps run side by side | large | **Built** 24 Dec 2026, branch claude/docked-android-apps, with the details of cards 4240-4244 (the Docked apps table below). Needs Aesop Fenestra's `launch --docked` and its feature word `docked`. The rules are tested, and the whole feature was run in the test virtual machine on 24 Dec 2026 (see the Docked apps note below for what was seen and what was not tried) |
| 2665A | The panel stays 260 DIP (1819A) for the launcher and the room's lists, widens to 440 while an app is docked, and narrows again when the app is closed or sent to its own window | small | **Built** (found in the code, 11 Dec 2026): files named under the table. **Changed by 4240A (24 Dec 2026):** the width while an app is docked is no longer a fixed 440 but follows the room's height, as for the phone's screen (`DockRules.Width`) |
| 2666A | No setup window. The Android tab is there from the start; the first "Add APK..." or store visit offers to get Aesop Fenestra (2657A), and everything else takes its defaults, changed later in Roda settings | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2667A | As Android: Aesop Fenestra refuses an update whose signing key differs from the installed app's, and Roda says why ("signed by someone else; remove the old one first if you trust it") | small | Aesop Fenestra change. **Built** (found in the code, 11 Dec 2026) on Roda's side (`AndroidRoom.cs`, `AndroidRoomService.cs`); Aesop Fenestra's side is in Erlbon/aesop-fenestra, not checked |
| 2668A | An App info page in the Android room for each app: version, size, data used, Stop, Clear cache, Clear data, Open its files, its window size (2661B), and Remove | medium | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2669A | A "Get apps" view in the Android room, drawn by Roda: search, the app's page, "Get", with progress. Roda calls Aesop Fenestra's F-Droid installer (2653C) and reads its answers as JSON. Updates from F-Droid join Roda's one "Check for updates" (2624A) | medium | Needs 2653C built in Aesop Fenestra |
| 2650A | Android apps also show among the Windows programs, A to Z and in the categories, with a small green mark on the icon's corner. Pinned to the program panel like any program | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2651A | Roda makes a real shortcut for each app in the user's own Start menu folder, under "Android apps", with the app's icon, so the Programs menu, categories, pins, search and Windows' search all find it. The shortcut starts Aesop Fenestra directly, so the app starts with Roda closed or removed. Removing the app removes the shortcut | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2652B | "Add Android app..." (a file picker) in the program panel's and the Programs menu's right-click menus, an "Add APK..." button in the Android room, and dropping an APK on the panel or the menu. Roda also opens .apk files from Explorer: a double-click asks "Add OpenCalc 3.2.0 to Roda?" first. Roda becomes the program for .apk files for the user's account | small | **Built** (found in the code, 11 Dec 2026) and, found built 21 Dec 2026 (main f6c2a891, not run on a screen), opening .apk files from Explorer too (`AndroidShortcuts.RegisterApk`) |
| 2653C | The F-Droid installer is built inside Aesop Fenestra (Erlbon/aesop-fenestra), with JSON answers; Roda's room only calls it. Decided in chat. The owner: "put the F-Droid installer in Aesop Fenestra" | - | Aesop Fenestra change |
| 2654B | One prefix in C:\Roda\Android, by 2642B's rule for large files, with the permissions Roda sets there. Roda sets AESOP_FENESTRA_PREFIX when it calls Aesop Fenestra, and its Start menu shortcuts do too. The owner: "Use Rodas folders. I hate %userprofile% from windows. We want to put stuff down to the root where we can copy it manually if we want to." | small | Roda's own choice; Aesop Fenestra's default stays 2605B. **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2655A | An "Android storage" item in the Places menu, shown once an Android app has been added, opening the shared storage folder in Explorer | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2656A | Roda calls aesopfenestra.exe itself now, through one small class that only starts it and reads its answers. When Spoke-Quadrum is built, that class moves there if Quadrum takes the machines' engines | small | **Built** (found in the code, 11 Dec 2026): files named under the table |
| 2657A | As QEMU (2630A, section 4): Aesop Fenestra is published as a release of Erlbon/aesop-fenestra with its SHA256SUMS. The first "Add Android app..." offers "Get Roda's Aesop Fenestra", shows the size and downloads it into C:\Roda\AesopFenestra on a yes; "Use one I have..." picks a aesopfenestra.exe elsewhere, kept in Settings. Until the first release, only "Use one I have..." works. The Spoke Manager (3ac) takes this over when it is built | small | **Built** (found in the code, 11 Dec 2026), through the Spoke Manager as 2677A (section 3ac) |
| 2658A | Each app shows in the window bar as its own program: its own name and icon on the button, its own group. In Aesop Fenestra: the window title becomes the app's name, the window icon the app's icon, and each app gets its own Windows app ID, the same one its Start menu shortcut carries | small | Aesop Fenestra change |
| 2659A | Aesop Fenestra reads an app's name, version and size and prints them as JSON, and writes its icon as a PNG, drawing adaptive icons itself. Roda keeps a copy of each icon | medium | Aesop Fenestra change |
| 2660B | As 2630A (3ac): Remove keeps the app's settings and data, with a tick "Also remove its settings and data", unticked. Adding the app again brings them back. Needs a "keep data" switch on Aesop Fenestra's uninstall | small | Aesop Fenestra change. **Built** (found in the code, 11 Dec 2026) on Roda's side (`AndroidRoom.cs`, `AndroidRoomService.cs`); Aesop Fenestra's side is in Erlbon/aesop-fenestra, not checked |
| 2661B | A size per app in its right-click menu and App info page: Phone, Large phone, Tablet. Used at the app's next start. Needs a size option on Aesop Fenestra's command line | small | Aesop Fenestra change. **Built** (found in the code, 11 Dec 2026) on Roda's side (`AndroidRoom.cs`, `AndroidRoomService.cs`); Aesop Fenestra's side is in Erlbon/aesop-fenestra, not checked |

**Built** (found in the code, 11 Dec 2026), the Android room's rows marked above: `src/Roda.ActionCentre/AndroidRoom.cs`, `AppBarPanel.Android.cs`; `src/Roda.Machines/AesopFenestra.cs`, `AndroidShortcuts.cs`; `src/Roda.MenuBar/AndroidRoomService.cs`; tests in `AndroidTests.cs`, `AndroidRoomTests.cs` and `AndroidMarkTests.cs`. Built since (24 Dec 2026): 2664C, a running app docked in the left bar. Not built then: 2669A (the "Get apps" view; only the constant `AesopFenestra.FDroid`) and opening .apk files from Explorer (2652B). Changes inside Aesop Fenestra (2653C, 2658A, 2659A and Aesop Fenestra's side of 2660B, 2661B, 2667A) are in another repository and were not checked.

Not choices, written down so they are not asked: a running app's button brings it forward instead of starting it again; a newer APK of an installed app updates it and keeps its data; nothing downloads without a yes (411).

**"Get apps" (2669A), its details decided 23 Dec 2026, cards 4230-4235.** **Built** on Roda's side 23 Dec 2026 and used in a virtual machine with a real Aesop Fenestra and F-Droid's list on 24 Dec 2026 (`docs/android-room-handover.md`). It needs an Aesop Fenestra with the `fdroid` command (2653C).

| Card | What |
|---|---|
| 4230A | The way in is a line at the foot of the Android room, above "Add app...". The owner: "Either we write "Get apps from F-Droid" , or Get apps leads into a short menu with F-Droid on it, and we can add further sources later." |
| 4231A | Search results are rows: the icon, the name, one line about the app, and Get, Open or Update on the row |
| 4232A | Before a search the page shows the most recently updated apps |
| 4233A | Updates as on the phone: Roda looks once a day and updates the apps by itself. A tick box turns that off. An app that is open is left alone until it is closed. The very first fetch of F-Droid's list asks once |
| 4234A | Apps with parts written for the phone's own processor show a plain warning and can still be fetched |
| 4235A | Apps F-Droid warns about are all shown, with the warning in plain words on the row and on the app's page |

**Docked apps (2664C), its details decided 24 Dec 2026, cards 4240-4244.** Built on branch claude/docked-android-apps: the rules are `AndroidDocking` in `AndroidRoom.cs` and `DockRules.cs`, the shared spot `DockSpot.cs` (the Phone room uses it too), the room's drawing `AppBarPanel.Android.cs`, the service `AndroidRoomService.Docked.cs`; `Roda.Interop.DockedWindows` lets the window bar and the panel's list keep a button for an app whose window is hidden.

| Card | What |
|---|---|
| 4240A | The panel's width with an app docked follows the room's height, as for the phone's screen: the app as tall as the room, the panel just wide enough, at least 260 DIP and at most half the screen. The app's window includes the engine's Back bar (40 DIP) |
| 4241A | A docked app hides with the panel and keeps running. Its button stays in the window bar and brings the panel back with the app in it |
| 4242A | An app set to Tablet size opens in its own window unless it is docked from its menu ("Dock in the panel"); the choice is remembered per app |
| 4243A | The app takes the room, with a thin line above it: "All apps" at the left, "Open in its own window" and "Stop" as icons at the right |
| 4244A | An app started from the Start menu or by a file is not docked |

Run in the test virtual machine on 24 Dec 2026 (Roda 0.4.1682 from this branch, Aesop Fenestra 0.1.0 with `docked`): a Tablet-size app opens in its own window until "Dock in the panel" is chosen; a docked app has no title bar, the panel is as wide as its window (about 380 pixels for a Tablet and 334 for a Phone size, measured on the screen picture); "All apps" narrows the panel and the app keeps running; a second app docks and the first hides, each with its button in the window bar, and a press on a button swaps them; both hide with the panel; Stop closes only the shown app and its button goes; "Open in its own window" gives the window its title bar and taskbar button without a restart, and the choice is remembered across a Roda restart; a press on an app that runs in its own window starts no second copy and does not dock it. Two faults were found and fixed in the same branch: a press in the window bar closed the panel again at once when the pointer had just left it, and quitting Roda left a docked app running with its window hidden (every docked app now gets its own window back when the panel ends). Not tried: typing in a docked app, 125 % and 150 % scaling, a second screen, Roda ended from outside while an app is docked.

**As on the phone** (the owner, 11 Dec 2026: "We need to keep the android experience the same as on the phone. Msjw"; the
rule is in `docs/design.md`, section 1). What it asks of the room, against what is decided or built. Not yet cards:

| On the phone | In Roda today | The gap |
|---|---|---|
| Apps come from a store: search, tap Install | "Add APK..." (built); a "Get apps" view over F-Droid, open-source apps only (2669A, built) | Most phone apps are only in Google Play, which is Google's and cannot ship with Roda. Open options to look at: microG (Apache-2.0, an open stand-in for Google's Play services) and a Play client such as Aurora Store (GPL; Google's terms to check first). Not decided |
| Google's services behind the apps: push notifications, sign-in, maps | None in Aesop Fenestra; none planned | Many apps fail or never notify without them. microG is the open candidate; how much of it Aesop Fenestra can carry is not known |
| Apps that check the device (banks, ID apps, some streaming and games) | - | These refuse any device Google has not certified: Aesop Fenestra, Waydroid and WSA without Google's apps alike. They will not run in Roda. MSJW: Roda says so before installing, from the app's store page, not by a crash later |
| The app's own name and icon | Decided (2658A, 2659A, Aesop Fenestra changes) | Inside Aesop Fenestra; not checked in this repository |
| Phone-shaped window | Phone, Large phone and Tablet sizes (2661B, built); docked in the left bar (2664C, built 24 Dec 2026) | Rotation when the app asks for it |
| Back, home, recent apps | Not found | Back on the mouse's back button and Esc, home and recent apps from the window's own controls: to be decided on a page |
| Notifications in one place | Not found | Each Android notification as a notice in Roda's status panel, with its actions |
| Updates happen by themselves | F-Droid updates join Roda's one "Check for updates" (2669A) | On the phone they happen without asking: by themselves, as MSJW asks, with a setting to turn that off |
| Nothing to set up | No setup window (2666A, built); Aesop Fenestra fetched on the first app (2657A) | Holds for Aesop Fenestra. The Waydroid route (section 4) needs a custom WSL kernel, so it only fits if Roda does all of it itself |

The owner's four questions, answered on the page: what the room manages (the apps, their data, sizes, icons, the store), whether a harness is needed (no setup window, 2666A; Aesop Fenestra's own test harness is its headless mode), what to borrow from the Android project (the app drawer's layout, the signer rule 2667A, the App info page 2668A; ideas and Apache-2.0 code only), and an F-Droid installer (2653C, in Aesop Fenestra).

## 3ae. Built: programs through Spoke-Capio (10 Dec 2026, slice 5)

Spoke-Capio (`github.com/Erlbon/Spoke-Capio`, Apache 2.0, in `Spokes/Spoke-Capio` as a git submodule) installs
programs and keeps them up to date: Pinget.Core first, then Windows' own winget, then Chocolatey. Packages are matched
by id and source, never by name. W11PPI uses the same engine through `capio.exe`.

| What | Note |
|---|---|
| Update offers in the action centre | Checked 2 minutes after Roda starts, then every 6 hours. One alert, "5 programs have updates", whose button opens Program updates. Nothing is installed without a click. A dismissed alert comes back only when something new is offered |
| Program updates window | Each program with its installed and offered version, Update, and Hold (skip this version, pause for 30 days, hold until unheld). A program linked to its package by its name only gets "Check..." instead of Update, and is updated only after you confirm it is that program. Update all skips those. Held programs are listed below, with Unhold |
| Add recommended programs | The Add button left of Edit at the top of the Programs menu. Roda's list (`src/Roda.Programs/recommended-programs.tsv`, Spoke-Capio's program-list format) under the Programs menu's headings; nothing is ticked, programs already on the PC are marked. Installing accepts each program's licence terms (the window says so) |
| Administrator rights: one prompt per batch | Roda runs without them. What needs them goes through `RodaPrograms.exe` beside Roda.exe, started once per batch (Install, Update all) with one UAC prompt; it writes each result as a line of JSON to a file Roda reads while it grows. For an administrator (Windows asks only for a yes) a batch of two programs or more goes there whole, all but the Store's apps, so the installers' own prompts do not come one by one either; for a standard user (the prompt asks for another account) only Chocolatey's packages go there, since per-user programs must not land in the other account. The owner, 14 Dec 2026: "RodaPrograms prompts for each program installation. That can really not work like that" |
| Progress window with Pause and Stop | The owner, 14 Dec 2026: "we need an update window with a progress indicator, where we can pause or stop the process". Installs and updates both open it over their window: a bar, the program being worked on, a line per program with its outcome as it comes, Pause (Resume) and Stop. Both act between programs, never cutting off a running installer (one stopped halfway can leave a broken program); `RodaPrograms.exe` reads them from a `.control` file beside its result file before each program. The window cannot be closed until the batch is done; it points to Stop. A program's Chocolatey `.install` twin is now updated even when the program's own update failed (before, only after it succeeded) |
| How Roda uses the engine | Since 23 Dec 2026 as a part of its own: Roda starts `capio.exe --json` for each question and each installation (`src/Roda.Programs/CapioClient.cs`) and loads none of its code. Roda's setup brings a starting copy; a newer one from the Spokes page is used when there is one. `RodaPrograms.exe`, with administrator rights, runs only the `capio.exe` beside itself, never the one in the user's own folder, so Chocolatey's packages and batches get a newer Capio with the next Roda. Holds and confirmed matches stay where they were (`%LOCALAPPDATA%\Spoke-Capio`). While Capio's files are replaced, Roda waits for program work to finish and starts none. As it was: the class library in-process |
| Desktop build only | RodaPE has none of it (the projects are referenced only when `RodaPE` is not true) |
| Decided 14 Dec 2026, built the same day except the icons (cards 3090-3094; page "Roda: the Programs menu's Add button and the Program updates window") | **3090A** the button and the window's title are "Install programs". **3091B** the Install window as boxes side by side with a search, "Open source only" and "Hide installed", resizable, and the tiers: the owner, "We already started on tiers for this, choice, classic, paid, etc." (the `stamps` column of Spoke-Capio's list format: `classic`, `choice`, `new`, `paid`, `shareware`; not W11PPI's core, optional and heavy). **3092A** each row: name, note and licence; Roda picks winget or Chocolatey itself. **3093A** the list starts from W11PPI's 74 programs in Spoke-Capio's format, Roda's 25 on top, a program both have shown once; the owner reads the new lines before they ship. **3094A** the Program updates window as boxes with the program's icon, a clean name (no version or "(x64)"), "via winget" or "via Chocolatey", Chocolatey's `.install` twins folded into one row, and "Update all" counting programs. **Hold is not a button of its own** (the owner: "It is certainly not good UX to do it where a user goes to update his programs. Make the update have a caret next to it if you really must have it here. It is not worth a single, highly confusing button."): Update gets a caret with Hold inside. Built 14 Dec 2026 (PR 260, no question needed): the updates window opens on the last check, and the Install window shows its list at once and marks the installed programs when they are read. **Built 14 Dec 2026** (branch claude/install-programs-window, tried in a test window, not in a running Roda): the button and window are "Install programs"; the window is boxes in as many columns as fit, resizable, with search, Open source only, Hide installed and the Classic and Choice tick boxes (tri-state, they tick that tier's programs still on offer), All and None on each box, licence and stamps on each row; the list is 77 programs (Roda's 25 and 52 from W11PPI's enabled packs; the stamps and the licences, the W11PPI ones from its packs and Roda's own 25 from memory, are a first proposal for the owner to read); the updates window is one box per group with clean names (Roda's list gives 7-Zip for 7zip), "via winget" or "via Chocolatey", Chocolatey's `.install` twins folded (53 waiting updates show as 49 rows, Update all (45)), and Hold under a caret on Update. **Built 25 Dec 2026:** the program's icon in the updates window, from Windows' own list of installed programs or else the Start menu |
| Still open | A live batch through the one UAC prompt, and the progress window, seen in a running Roda (the helper's batch, Pause and Stop were run on 14 Dec 2026 without elevation, on programs already installed); the program list grows by hand (every id checked against winget and Chocolatey on 10 Dec 2026; FileZilla is Chocolatey-only, winget no longer has it) |
| Helium (13 Dec 2026) | Added as the first web browser on the list (the owner: "I was thinking making it a recommended program to be installed"; "This is a better browser to offer our users than Chrome"). Helium (github.com/imputnet/helium) is a Chromium browser built on ungoogled-chromium, GPL-3.0, so a program of its own beside Roda, never code in it. winget `ImputNet.Helium` installs Helium's own GitHub release; Chocolatey `helium` is a community package (Mateleo/helium-chocolatey), the last route. Chrome stays on the list. Not forked: a Chromium build and its release pace are not a shell's work |

## 3af. Decided Yes: fewer wake-ups in an idle Roda (11 Dec 2026, cards 2690-2698, worklist W10)

An idle Roda woke its UI thread about 200 to 290 times a second; Explorer wakes about 80. Timer ticks cause about 45 of
the 50 to 55 causes a second, and four 100 ms timers make 36 of those (the two panels' edge checks, and two inside
ManagedShell). The counter and how to use it: the build handover, "Counting what wakes an idle Roda".

| Card | What | Status |
|---|---|---|
| 2690A | The panels open when the pointer enters their edge strip; the 100 ms check runs only while a panel is open. The slow jobs on the same timers go to one 1 s timer. Without edge strips the old check stays | built (found in the code, 11 Dec 2026) |
| 2691A | At start Roda sets ManagedShell's two 100 ms timers (taskbar and tray check) to 1 s. A test names the two private fields, so a package update is noticed. Then an upstream suggestion to ManagedShell, posted only on the owner's yes | built (found in the code, 11 Dec 2026) |
| 2692A | The desktop list is read on foreground change and on Roda's own desktop switch, with a 2 s safety timer in place of the 300 ms one | built (found in the code, 11 Dec 2026) |
| 2693A | The front program menu uses Windows' foreground and name-change events, no timer | built (found in the code, 11 Dec 2026) |
| 2694B, 2695B | Keep as is | decided |
| 2696B | Measure Explorer again after the fixes; look for the cause only if it is still about twice as busy | after the fixes |
| 2697A | The wake-up counter stays in main, off by default (`WakeTrace.cs`; the build handover has the note for developers) | built |
| 2698A | A limit for an idle Roda (wake-ups a second and processor share), set from the fixed Roda's numbers and checked with the counter before each release | written below |

**Status 11 Dec 2026:** 2690A to 2693A and 2697A are built (branch claude/wake-fixes). Measured on one laptop, same build
flavour, five minutes after start, mouse at rest: the UI thread was switched in 148 times a second before and 30 to 71
after; the whole process 160 before and 61 to 86 after; processor share 1.2 percent before, 0.7 after. The counter
showed about 20 wake-up causes a second left (posted messages 11, dispatcher jobs 7, WinEvents 0 to 2), against 50 to 55.
2696B: Explorer measured 7.7 a second with Roda and 3.8 without, no clear difference, so no cause hunt.

**14 Dec 2026:** the counter showed the idle UI thread busy again (about 130 title-length messages, 16 glide ticks and
20 timer messages a second): the closed status panel's big clock glided off the screen and woke the title-bar pins at
every redraw. Fixed in branch claude/idle-wakes (cause and fixes: the build handover, "Counting what wakes an idle Roda").
Measured on the same laptop, panel closed, a few minutes after start, the counter's quietest reports: posted messages
89 to 122 a second before, 12 to 13 after; sent messages 131 to 169 before, 1 to 2 after; dispatcher jobs 69 to 98
before, 9 after. Left, and over the limit of 30 causes in some reports: WinEvents from the pin's location hook on the
front program (its mouse pointer and text cursor, 0 to 25 a second), and about 3 timer messages a second.

**The limit (2698A), an idle Roda** (desktop build, the mouse at rest, nothing open, measured five minutes or more after
start, on a PC with the laptop's two screens or fewer):

| What | Limit | Measured after the fixes |
|---|---|---|
| Wake-ups a second, all of Roda's threads (thread switches) | 100 | 61 to 86 |
| Wake-ups a second, the UI thread | 80 | 30 to 71 |
| Processor share of one core | 1.5 percent | 0.7 percent (the first three minutes after start run higher: update check, program list) |
| Wake-up causes a second named by the counter (posted messages, dispatcher jobs, WinEvents) | 30 | about 20 |
| Timers at 500 ms or faster running with no panel open | none | none |

Check it with the counter (the build handover, "Counting what wakes an idle Roda") and a per-thread context-switch count over
a minute, before each release. A figure above the limit is looked at before the release goes out; a cause that must stay
(a timer under a second) gets a reason and a note in the log. The limit is a first one, set from two to three runs: change
it when a better measurement shows it is wrong, and write why.

## 3ag. Decided Yes, being built: the volume controls (11 Dec 2026, cards 2700-2708, rows 887 and 888)

The owner found Roda's volume controls unsatisfactory. The review is in the session's notes (volume-review.md: one master slider, no speaker choice, no
per-program volume, a 2 s polling timer, the popup stale while open, two different controls behind one icon). Rows 887 and 888 (decided Yes on
4 Dec 2026) are built together with the answers below.

| Card | What | Status |
|---|---|---|
| 887 | In the volume popup: the speaker you listen on (a list, sets Windows' default for all roles), and each program's own volume. Per-program speaker choice (unofficial Windows call, as EarTrumpet does it) marked Experimental, hidden if Windows refuses. Code from EarTrumpet (MIT; its exclusion clause stays; the files say what was taken) | built |
| 888 | The wheel over the speaker changes the volume; Core Audio events in place of the polling timers | built |
| 2700A | One popup with the programs in a foldable section (it remembers how you left it, folded the first time). The volume control is drawn as a wedge, not a line | built |
| 2701A | A speaker button left of the slider mutes and shows the state (the four drawings of 2594A); the "Mute" check box goes | built |
| 2702B | The wheel steps 2 %, and 1 % with Shift; touchpad movements are added up to whole notches | built |
| 2703A | A middle click on the speaker mutes and unmutes | built |
| 2704B | Every program with a sound entry is listed, the silent ones dimmed; playing ones first | built |
| 2705A | The same popup on the menu bar's speaker when the status panel is off, and in RodaPE; the right-click menu (Sound settings, Volume mixer) stays | built |
| 2706A | No Roda on-screen display for now; wait for the logon-shell VM round to show whether Windows' own volume pop-up is missing | decided, not built (waits for the VM round) |
| 2707A | The master is the stepped edge with a needle (12 steps); each program is a stepped line (8 segments, 6 px) with its needle shown when pointed at | built |
| 2708A | A volume meter in both the stepped edge and the stepped lines, on the master and on every program that makes sound; it runs only while the popup is open | built |

The meter's timer (about 20 a second) exists only while the popup is open. It is the one timer under a second this work adds, with that reason; the
idle Roda has none (limit in 3af). The mockups (the stepped edge, the line, the meter) are in the review folder outside the repository.

## 3ah. Decided Yes: the Code room's job dispatcher and quota strip (11 Dec 2026, cards 2750-2755)

The owner, 11 Dec 2026, in order: "is there absolutely NO way to have a reliable claude job dispatcher demon going?"; "I meant this as a general Claude watcher, not just LiberNT"; "I want the test dispatcher to work in Roda, for the Code room"; "ideally, not just for Claude, but for all AI agents"; "the Code room also needs an indicator of the weekly and 5h quotas". A test dispatcher was built first (11 Dec, 15:33 to 15:37, Windows 11 x64, PowerShell 5.1) and its scheduled task removed at his word. What it measured and what is not tested: [code-room-dispatcher-handover.md](code-room-dispatcher-handover.md). He answered the six cards on 11 Dec 2026, all as recommended: 2750A 2751A 2752B 2753A 2754B 2755A. The decision page is kept outside the repository.

| Card | What | Size | Note |
|---|---|---|---|
| 2750A | The dispatcher's code lives inside Spoke-Struo: one repo for the Code room's engine, with the dispatcher as its first part, created when the build starts | - | Part built: the repo was made on 12 Dec 2026 (github.com/Erlbon/Spoke-Struo, Apache 2.0, public) with the test dispatcher scripts and a design note; carried in Roda as a submodule in Spokes/Spoke-Struo (12 Dec 2026), not built or called by Roda; the dispatcher stays PowerShell (the owner, 13 Dec 2026: keep it and finish it, no program; cards 2982B-2986C) |
| 2751A | Where the quota numbers come from: measure first what a program outside the Claude app can read (a command, a status-line feed, a file); the quota strip is built after, from what works. Until then the strip says "unknown", never a guessed number | - | Measured 12 Dec 2026; account answered A (12 Dec, about 00:10): the strip shows the terminal account, labelled "Claude Code CLI" with its plan, from the status-line file with its age; the app's account can come later. **Built 12 Dec 2026 (strip on the Code room's bar, his pick "A, on the bar" from the mockups):** `src/Roda.Ai/ClaudeQuota.cs` reads Spoke-Struo's quota file (`%USERPROFILE%\.spoke-struo\quota\claude-code-cli.json`, the folder `STRUO_HOME` replaces) and words it; `src/Roda.FeatureDesktops/QuotaStrip.cs` draws "5 h [bar] 45% Week [bar] 27%" on the right of the Code bar, before the layout button (`FeatureBar.SetQuota`, `AiQuotaBar` in `FeatureDesktopHost.Ai.cs`; the file is read again every 30 seconds). A reading older than an hour is drawn dim with "read 3 h ago"; no file is "Quota unknown"; a window that has reset since the file was written shows "-"; a bar turns amber from 80%. The hover box gives the label, both reset times and the age. Tests: `QuotaTests` (Roda.Ai.Tests) and `QuotaBarTests` (Roda.FeatureDesktops.Tests); the drawing was rendered and looked at in a scratch harness, not yet in a running Roda. The feed needs a `statusLine` entry in the user settings (see `docs/ADAPTER-CLAUDE-CODE.md` in Spoke-Struo): not switched on |
| 2752B | A job may carry a limit: "do not start while the 5-hour limit is above 80%", or "wait for the reset". Jobs without a limit start as today | - | Part built (12 Dec 2026): the dispatcher holds a limited job until a fresh quota reading meets the limit, and the Jobs list shows the limit and why it is held. A limit is set from the Jobs list's New job form. The feed (status line) is switched on in the user settings; no real reading seen yet |
| 2753A | Claude Code gets the first adapter. Other agents run as plain commands until they are installed and an adapter is asked for | - | Part built: merged into Spoke-Struo on 12 Dec 2026 (`docs/ADAPTER-CLAUDE-CODE.md` there): the command line, the answer, the quota feed. Tested with a stand-in for claude and run once with a real prompt (a Haiku "ok"); the status-line script is not yet seen in a live terminal |
| 2754B | A real agent prompt job waits in the queue until the owner presses Allow; scripts (a build check, a VM test) start on their own | - | Part built: the dispatcher's Allow gate and `allow-job.ps1` are in Spoke-Struo (12 Dec 2026). The Jobs button with the queue list, Allow and Cancel is built in the Code room's bar (12 Dec 2026, his pick "A, Jobs button"); not seen in a running Roda, and the dispatcher stays PowerShell (the owner, 13 Dec 2026: keep it and finish it, no program; cards 2982B-2986C) |
| 2755A | The scheduled task runs only while the user is logged on (what the test used): no stored password, nothing runs at the sign-in screen | - | Part built: the prototype is registered that way |
| 2982B | A job carries its own time limit: "Stop after" in the New job form, default 120 minutes, empty = never. Without a value a Claude Code job gets 120 minutes and a script none | - | Built 13 Dec 2026 |
| 2983A | The dispatcher deletes finished jobs, their answers and logs after 30 days, and cuts its log file to its last 30 days | - | Built 13 Dec 2026 |
| 2984C | A lost or failed job gets a "Run again" button in the Jobs list; an agent prompt waits for Allow again | - | Built 13 Dec 2026 |
| 2985A | The scheduled task is named "Spoke-Struo dispatcher"; the installer removes the old AgentDispatcherTest | - | Built 13 Dec 2026; installer not yet run on the real task |
| 2986C | The Jobs list foot has "Start it" (registers the task) and, when it runs, "Remove"; both ask first | - | Built 13 Dec 2026 |
| 3004A | The Tool row of the New job form is a drop-down: Claude Code CLI or Antigravity CLI (agy). The quota beside it follows the tool. The Jobs list marks each job with its tool; `enqueue-agy.ps1` queues an agy job from the command line | - | Built 13 Dec 2026 |
| 3005C | An agy job has a Mode (auto, accept-edits, plan) and an "approve everything" box, marked dangerous and ticked by default in the form | - | Built 13 Dec 2026 |
| 3006A | agy's quota is read with `agy usage --json` while an agy job waits or runs, shown in the strip, usable in a job's quota limit | - | Built 13 Dec 2026 |
| 3007A | Built against the real agy: the owner installs it and signs in | - | Done 13 Dec 2026 |
| 3008A | The answer window draws the answer from Markdown (Markdig); raw HTML in an answer is shown as text; the page runs no script and loads nothing | - | Built 13 Dec 2026 |
| 3009B | A click on a done job's answer line opens the whole answer in a new window each time | - | Built 13 Dec 2026 |
| 3010B | A header with the name, tool, model and run time, and the prompt folded under it | - | Built 13 Dec 2026 |
| 3011A | Only done jobs open the answer window; failed and lost jobs keep their one-line note | - | Decided 13 Dec 2026 |

Already settled before the cards (his words and rules, 8 and 11 Dec 2026): the dispatcher serves all AI agents; the Code room shows the 5-hour and the weekly quotas; an engine is its own program and process (so the dispatcher is not inside Roda; the Code room shows and controls it).

## 3ai. Built: the screen grabber as Spoke-Fanum (11 Dec 2026)

The owner, 11 Dec 2026: "Turn fanum into a spoke". The screen grabber (3d) moves out of Roda into Spoke-Fanum
(`github.com/Erlbon/Spoke-Fanum`, Apache 2.0, in `Spokes/Spoke-Fanum` as a git submodule), the name section 5 and
2541 gave it. What the grabber does is unchanged.

| What | Note |
|---|---|
| The code | `src/Roda.ScreenGrab` is now Spoke-Fanum's `src/Fanum.Engine`, and its tests `tests/Fanum.Tests`; the namespace `Roda.ScreenGrab` is now `Fanum.Engine`. Nothing else in the code changed. Roda's camera item, keys, settings and Send to AI stay in Roda (`ScreenGrabService.cs` and the files beside it) and call the engine as before |
| How Roda uses it | Since 22 Dec 2026 as a separate program (2853; 2670A replaced): Roda loads none of Fanum's code. It keeps `fanum.exe` running and talks to it over its input and output (`src/Roda.Common/FanumClient.cs`; the messages are in Fanum's README, "For Roda"). The key hook, the picker, the text reader and the clipboard work are Fanum's; Roda keeps the hot keys behind the hook, the camera menu, the settings, the grabs in the status panel (it holds their pictures) and Send to AI. When `fanum.exe` ends by itself, Roda starts it again and says so; three times in ten minutes switches the grabber off. Until then it was built in |
| RodaPE | Carries the same `fanum.exe`, without the text reader (`-p:RodaPE=true` or `-p:FanumNoText=true` leaves out the WinRT DLLs), and Roda registers the keys itself, as before |
| Spokes page | A row "Spoke-Fanum" with its own updates since 22 Dec 2026. Roda's setup carries a starting copy, so the Print Screen keys work without a download |
| Notices | Captura's and PowerToys' MIT notices are in Spoke-Fanum's `THIRD-PARTY-NOTICES.md`; Roda's notices keep them, with the new paths, since Roda ships the code |
| Still open | Use of `fanum.exe` without Roda, and the name check before its first release (2540B). Screen recording (section 4) goes into Spoke-Fanum when it comes |

## 3aj. Built: the file search as Spoke-Indago, now Spoke-Aliquid (11 Dec 2026)

**Renamed to Spoke-Aliquid on 23 Dec 2026** (the owner: "aliquid it is", "fits as a rip-off of everything"): the name check
(2540B) found INDAGO as another company's trademark in software. Aliquid is Latin for "something". Code, folders, the
submodule (`Spokes/Spoke-Aliquid`) and the repository carry the new name; what is below and in older sections says Indago.
The names on the PC did not change.

The owner, 11 Dec 2026: "yes, turn indago into a spoke", keeping the programs' names for now. The file search (4c) moves
out of Roda into Spoke-Indago (`github.com/Erlbon/Spoke-Indago`, Apache 2.0, in `Spokes/Spoke-Indago` as a git
submodule), the name section 5 gave it. What the search does is unchanged.

| What | Note |
|---|---|
| The code | `src/Roda.Search`, `src/Roda.Search.Host`, `src/Roda.Find` and `src/Roda.Search.Tests` are now Spoke-Indago's `Indago.Engine`, `Indago.Host`, `Indago.Find` and `Indago.Tests`, with namespaces to match. Nothing else in the code changed. Roda's own search parts stay in Roda (`Roda.Search.Shell`: the menu bar's search box and "Find files...") and use the engine as before |
| Names on the PC | Unchanged: `RodaSearchHost.exe` and `RodaFind.exe` beside Roda.exe, the logon task "Roda search", the pipe and its mutex. PCs that have the helper keep working, and no setup step changes |
| How Roda uses it | Since 22 Dec 2026 as separate programs: Roda loads none of Indago's code. It starts `RodaFind.exe` and `RodaSearchHost.exe` and asks the helper over the pipe (`src/Roda.Common/IndagoClient.cs`; the rules between the two are in Indago's README). Roda's solution still builds all four projects and runs Indago.Tests |
| The starting copy | Roda.exe references the two programs, so they are built and published beside it, in the desktop build and in RodaPE. Search works on a new or offline PC, and the setup grows by nothing, since they share Roda's .NET runtime. A newer Indago from the Spokes page goes in `Spokes\Indago` with a runtime of its own; Roda runs the newer of the two (`SpokeRecords.OrCarried`) |
| Fast search after an update | The helper runs from its copy in `%ProgramFiles%\Roda\SearchHost` (2825), which only an administrator can replace. An update of Indago from the Spokes page asks for that once; after a no the older helper goes on answering. An update of Roda itself still does not renew it |
| RodaPE | As before: `-p:RodaPE=true` (or `-p:IndagoPE=true`) sets Spoke-Indago's own `INDAGO_PE`, in place of `RODAPE`, so RodaFind runs the engine in its window, shows deleted files and copies to the stick |
| Roda's look | RodaFind still reads Roda's theme from Roda's settings.json and theme files. It has its own copy of Roda's theme-name rules (`ThemeNames.cs`), which it used to compile in from Roda.Common; Roda's ThemeNamesCopyTests fails when the two differ |
| Spokes page | A row "Spoke-Indago" with its version and Update. Remove takes a newer Indago away, and the starting copy is used again |
| Still open | Names of its own on the PC (Indago in place of RodaFind and RodaSearchHost), which need the setup and the update to move the logon task over. The plans in section 5 (a smarter search field, search by picture; Alt+Space is built in Roda, 3ak) go into Spoke-Indago |

## 3ak. Built: the search in the centre of the screen on Alt+Space (11 Dec 2026)

The owner, 11 Dec 2026: "Can we add alt-space to maximise the bar in the centre?", the wish in section 5 under Spoke-Indago
(9 Dec 2026: "Alt+Space zooms the search toward the user: it takes the centre of the screen with a dropdown, for the
more serious queries"). The first piece of 1629B. The menu-bar box stays for quick searches. Then, the same day: "It
needs to be a rather big search area, and it stays until you click outside or press alt-space again", and "We also need
a visual transition".

| What | Note |
|---|---|
| The key | Alt+Space, on by default, in the Keys list on the Menu Bar page as "Search in the centre" (`EnableCentreSearchHotKey`, `CentreSearchHotKey`), with "taken" when another program holds it. Both builds, wherever Roda's file search is on. Pressed again, it closes the search |
| Windows' window menu | Alt+Space is also Windows' own window menu (move, size, close). Decided by this request: Roda's search has the key; the window menu is still there on a right-click on a title bar, and turning the key off in the Keys list gives Alt+Space back to Windows |
| What it shows | A big search area in the middle of the screen with the mouse on it, on a dimmed screen: about two thirds of the screen's width and three quarters of its height (at least 720 by 460, at most 1280 by 1000), with a large field at the top and the results under it. While the field is empty the area says what can be typed (a few letters; a space first for a command such as " timer 25"; the keys). It finds what the menu-bar box finds (clock commands, machines, programs, files and folders, "Show all" in RodaFind), with room for more: 10 programs and 40 files in place of 5 and 10 |
| The transition | It zooms out of the menu-bar box's button on that screen to its full size while the screen dims (240 ms), and zooms back into the button when it closes (160 ms). Without a box on that screen it grows from a little smaller in the middle. Off when Windows' animations are off |
| The box grows into it | When the menu-bar box is open with text in it, Alt+Space moves the text over to the centre and closes the box |
| Closing | Only a click outside it (on the dimmed screen, the menu bar, RodaBar or another screen) or Alt+Space again; a window that comes forward by itself, or Alt+Tab, leaves it open. Esc empties the field. Choosing a result also closes it, so what it opened is not left under it. It keeps its text, chosen whole when it opens again: typing starts a new search, Enter repeats the last one |
| The code | `Roda.Search.Shell`: `CentreSearchWindow` (the window) and `SearchSession` (the searching, moved out of `FileSearchBox` so the box and the centre search the same way). It stays in Roda, not in Spoke-Indago: it searches Roda's Programs list, clock and machines as well as files. The key goes through the ToggleSearch command with `("centre", true)` |
| Sums | The owner, 11 Dec 2026: "I am thinking calc is a given". In both search fields, typed straight in: "250*1,08", "(2+3)^2", "sqrt(2)", "=17/4". The answer is the first row ("= 270", in the user's way of writing numbers) and is chosen, so Enter copies it without digit grouping; the sum stays in the field. A decimal point or comma; + - * / × ÷ ^ and brackets; pi and e; sqrt, abs, round, floor, ceil, ln, log. Left out on purpose: percent and sin/cos/tan, which each mean two things. A bare number or a name is never a sum. Roda's own code (`Roda.Common/Calculator.cs`, CalculatorTests) |
| The pocket calculator | The owner, 11 Dec 2026, with a photo of a white 1980s pocket calculator: "This one is better for me. I had one of these". In the centre search a pocket calculator of that kind slides in beside the results while the field holds a sum, and stays while the field is only numbers and operators (so it can be used key by key; a letter sends it away). Black keys, red C and AC, blue MR, M− and M+, a grey-green LCD with eight segment digits and the faint unlit segments, the red corner, "RODA" on the black band and "AUTO POWER-OFF". Roda's own drawing of that kind of calculator, not a copy of a maker's model (no maker's name or model number). The field is its tape: a clicked key changes the field, and the LCD shows what the field comes to (after an operator, what comes before it, as the real thing does). Keys typed on the keyboard press the same key on it; % and = typed while it is shown are its keys. % works as on a pocket calculator (200 + 10 % is 220), √ takes the root of what is shown, C clears the last number, AC all, M+ M− MR use a memory that lasts while Roda runs (an M on the LCD), OFF blanks the LCD until the next key, and it turns itself off after 3 minutes without one. Code: `PocketCalculator`, `SegmentDisplay` (drawn, no font), `Roda.Common/CalculatorKeys.cs` with CalculatorKeysTests |
| Web search | The owner, 11 Dec 2026: "None of the ones you listed are really good. Might as well use straight bing" (Google's results have got worse; DuckDuckGo, Startpage, Brave Search and Kagi were offered). The last row in both search fields, "Search the web for ...", opens Bing with the text in the browser. Not for a sum or a clock command, and not in RodaPE. Picking an engine with a word and Tab (as Launchy 3.0 and LaunchyQt do) is not built |
| Open windows | The owner, 11 Dec 2026: "add switching to open windows by name" (an idea from LaunchyQt's Tasky plugin; Roda's own code). Both search fields list the open windows whose title or program name holds every typed word, under "Open windows", after machines and before programs; the one used last comes first. Enter or a click brings the window forward, going to its desktop first when it is on another. They are the same windows the app bar shows (`Roda.ActionCentre/OpenWindows.cs`). A sum, a clock command or a matching machine still comes first on Enter |
| Volume | The owner, 11 Dec 2026: "Also add volume control. Vol 0 mutes, Vol 100 is full". In both search fields "vol 40" (also "volume 40", "volum 40", with or without "%") shows "Set the volume to 40 %" with the level now, chosen so Enter does it. "vol 0" mutes and keeps the level, so a later "vol 40" brings the sound back at 40 %; any other number sets the level and unmutes. The default speaker is opened, set and let go each time (`Roda.MenuBarExtensions/MasterVolume.cs`), so the volume popup need not be on; the menu-bar volume item follows. The rule is `VolumeLogic.Command`, with tests. Not in RodaPE, which has no audio service |
| Screen brightness | The owner, 11 Dec 2026: "Screen brightness can also go here". "bri 60" (also "brightness 60", and the Norwegian "lys 60" and "lysstyrke 60") sets every screen that allows it: a laptop's own screen through WMI, as Windows' slider does, and external monitors through DDC/CI, the monitor's own setting over the cable (some monitors have that switched off in their menu). 0 is the darkest the screen allows, not off. It runs in the background because monitors answer slowly. When no screen takes it, Windows' display page opens. `Roda.ActionCentre/QuickSettings.cs`; the rules are `Roda.Common/QuickCommands.cs`, with tests |
| Airplane mode | The owner, 11 Dec 2026: "And airplane mode". "airplane mode" or "flight mode" (or "flymodus") alone switches it; "airplane on" and "airplane off" (or "på" and "av") turn it that way; a bare "airplane" stays a search. The row says whether it is on now. It is switched through Windows' radio manager, the way the quick settings switch does; Windows does not document that, so when it refuses, Windows' airplane mode page opens instead. Not in RodaPE. Not yet tried on Windows: the radio manager's layout is from public examples, not from Microsoft |
| Wi-Fi and Bluetooth | The owner, 11 Dec 2026: "Add Wi-Fi and Bluetooth on/off too". "wifi on", "wifi off" (also "wi-fi" and "wlan"), "bluetooth on", "bluetooth off" (also "bt"), and "på" and "av" for on and off. Always with on or off, so a bare "bluetooth" stays a search. Switched through Windows' own radio switches (Windows.Devices.Radios), the ones its quick settings use, which need no administrator rights; reached the way Spoke-Fanum reaches Windows' text reader, so no new DLLs ship. If a switch on the PC, airplane mode or a missing radio stops it, Windows' Wi-Fi or Bluetooth page opens instead. `Roda.ActionCentre/Radios.cs`; the rules are in `QuickCommands`, with tests. Not in RodaPE |
| Dark mode | The owner, 11 Dec 2026: "Add dark mode on/off too". "dark mode" alone switches it; "dark mode on", "dark on", "dark mode off", "dark off" turn it that way; "light mode" turns light on. Norwegian: "mørk modus", "mørkt", "lys modus", with "på" and "av". A bare "dark" stays a search. The row says whether it is on now. It is the light/dark switch (1887C): Windows mode and App mode go together and Roda takes the theme from its "when dark" or "when light" list. Roda's theme service fills in `LightDarkSwitch` (`Roda.Common/WindowsMode.cs`); the rules are `QuickCommands.DarkMode`, with tests. Not in RodaPE |
| Still open | The rest of 1629B: learning what you pick, and naming the program that holds Alt+Space when Roda cannot have it (Windows does not say which program holds a key, so this needs another way). The "What is where" card (2012) lists the key by itself through its description; its picture has no label for the centre search yet. Not yet tried on Windows |

## 3am. Decided: no folder buttons on the menu bar, drive access is Roda's own (12 Dec 2026)

The owner, 12 Dec 2026: "The documents and downloads icons are redundant when we have a user folders icon - and the code
they open are legacy Cairo stuff anyway - all of that can go." Asked how far (only those two, all folder buttons but the
drive buttons, or everything): "3 - but add that we want to build that ourselves, and I might want to show the
partitions in the space we just vacated from the folders."

**Built** (desktop build): no folder buttons, no drive buttons, no » overflow, no dragging of folders onto the bar, and
the old folder pop-up is not compiled in. RodaPE keeps its own bars, folders included. This replaces 2616A's folder
buttons and 2612B's fold into » (the desktop button stays in the middle).

The icon buttons, chosen from mockups the same day: D, 36 DIP wide (was 30), the icons centred and drawn a size smaller
(1.2 times their grid, was 1.4), the wheel unchanged.

| Open | What |
|---|---|
| Drive access | Roda's own, not Cairo's: how a USB stick or another drive is reached from the bar or elsewhere. Not designed yet |
| Partitions | The owner might want the PC's partitions shown in the space the folders left. A possibility, not decided; mockups first |

## 3an. Decided: a second icon set the user can choose (12 Dec 2026)

The owner, 12 Dec 2026: "We are going to build a second set." The thin set (today's drawings) stays; the user chooses.
The owner then showed two sheets of attempts made with another assistant: "Do not import all of these icons as-is. That is
wrong. I want to suggest some of the impact here." So they are a reference for weight and presence (the second sheet:
solid, high-contrast shapes that read at 16 to 24 px), never artwork to copy.

Colour, the same day: "I think the use of colour can make us pop a bit more than other boring icons. Also very art deco".
So the second set is in colour. Which colours, and how they sit with the thin set's rule that colour is kept for what
matters (2593A, the wheel in the text colour), is decided with the first drawings; the thin set is unchanged.

After the first drawings, the same day: "I think C works well as classic - coloured". C is solid shapes in the bar's
text colour with one touch of colour each. Also from the owner: a microphone with fins, a sun and moon sign for sleep or
for light and dark, or a yin and yang for light and dark ("That would be art deco").
Another idea, the same day: "A totally different idea for icons, which would be a different icon set, would be to have
them as woodcuttings". Not drawn yet.

Chosen so far, 12 Dec 2026. Microphone: leaning to fins cut into the body's own outline, the middle blinking while the
microphone is in use; the plain body with stripes is the backup. Sleep, settled: a woodcut crescent with a face in
profile, its eye closed, looking right, inside the circle of the whole moon; a second, heavier cut for small sizes.
Light and dark: half sun and half moon ("L2 I think"). "With the new sleep icon, then the others - signout, restart
and shut down icons need a little refresh": two families drawn, not picked yet.
The full circle is for the moon only. The system buttons, being bigger, to be tried as faux brass, "like they were real
signs made in 1920s"; sign out is an EXIT sign, "exit is universal, no need to translate". Picked: a brass sign with the word beneath, on the panel. It must visibly
answer the pointer, "at least fill the text colour". Then: "Is it not better to light the signs from the inside out?
Which is what they would have done?" Settled, 12 Dec 2026, not built: the four system buttons (Sleep, Sign out,
Restart, Shut down) are brass plates with stepped corners, a cut double line, two screws and black enamel, the word
beneath; sleep is the woodcut moon, sign out reads EXIT in every language. At rest plain engraved brass; under the
pointer or keyboard focus the window inside the double line goes dark, the sign glows from within and the word turns
gold; pressed, the plate goes in. Drawn in code, no picture files.

"We are working on the coloured icon set. It should be the first selectable icon set, next to the old boring one"
(12 Dec 2026). So everything chosen above belongs to the coloured set, the brass buttons included; with the thin set
chosen, Roda looks as before.

Built, 12 Dec 2026 ("Yes, build it"): Settings, "Icons:", Thin lines or Colour and brass. The coloured set
(`Roda.Common/Icons/Colour.xaml`, and `Colour.Dark.xaml` over it on dark themes) holds the menu bar's four icons and
the wheel's gold hub, the four brass buttons, and half sun and half moon for light and dark. Not in it: the microphone,
since Roda has no microphone sign yet; the confirmation boxes' pictures; the other bar and panel icons.

Smaller, the same day: "I thought the system buttons were oversized as they were" and "the double border reads badly at
lower sizes". So the panel's plates are 28 high (row 54, was 62 with the thin icons), with the stepped edge only, no cut
lines or screws ("L2 at 28"). The double line stays for larger plates.

Later the same day, on photoreal pictures of the signs: "Yes, brushed", "No double lines, no screws", "Cut corners please",
then "Perfect. Use these". Tried as rendered pictures first, then drawn beside them: "Drawn is good, isn't it?" So the four
signs are drawn (brass with cut corners and a bevel, no lines or screws at any size), with one small repeating picture
for the brushing (`Icons/Brass/grain.png`). Not yet seen in the running panel.

**Built, the groundwork** (desktop build): an icon is a named resource (`Icon.<name>`, a DataTemplate, so it may hold
one line or many shapes, fills and colours); `IconSets` loads the thin set and lays the chosen one over it (a file
`IconSets\<name>.xaml`, the `IconSet` setting); a missing icon or set falls back to thin. The menu bar's Programs,
Places, Machines and Settings are in it; the wheel is Roda's mark and stays. No choice is shown in Settings while there
is one set.

| Open | What |
|---|---|
| The second set's drawings | Roda's own, one group at a time, each shown and approved first |
| The other icons | Status icons, the action centre, the window bar and menus move into the set, group by group |
| The choice in Settings | Added with the second set |

## 3ao. Decided, not built: emulators in the Games room, Spoke-Otium (12 Dec 2026, questions 2800-2806, all answered)

The owner, 7 Dec 2026, on the games desktop (2236B): "Also keep emulators in mind." Then, 12 Dec 2026: "Emulatorjs
should be a pretty low-hanging fruit", with a request to check whether it is the right project and which others to
look at. This section is that check and the plan it leads to. All seven questions at the end are answered (12 Dec
2026); what the Games room looks like with console games in it (2805) was decided on a page with mockups.

### The check of EmulatorJS

EmulatorJS (github.com/EmulatorJS/EmulatorJS, GPL-3.0) is RetroArch and its libretro cores compiled to WebAssembly,
with an interface in JavaScript on top. A page sets a few values and loads one script. Read on 12 Dec 2026: latest
stable 4.2.3, two maintainers, 121 open issues. Its last change was on 1 Dec 2026. Not checked: the year of that release. The cores' licences are under "Licences" below.

| Point | What was found | For Roda |
|---|---|---|
| Speed | WebAssembly has no recompiler at run time and limited access to the graphics card | 8- and 16-bit consoles and the handhelds of that time run well; PlayStation acceptably; N64, PSP, Saturn and 3DS poorly. GameCube, Wii and PlayStation 2 not at all (its own documents give Dolphin as one frame per five seconds) |
| Hosting | It must run in a frame of its own inside a web view; cores that use threads need two cross-origin headers on every file | Roda has WebView2 in the Web page room, but would have to serve the files itself with those headers |
| Cores | Fetched from EmulatorJS's own server unless copied; cores of one version do not work with another | A dependency on someone else's server at play time, or a copy of their builds to keep current |
| Saves and games | Saves are kept in the browser's store or handed over as downloads; a game is given as a web address | Against MSJW for files that are on the PC already: Roda would have to carry them in and out |
| Input and picture | The browser's gamepad support; no exclusive full screen, no variable refresh, no low-delay sound | A native program does all of these better |
| Licence | GPL-3.0 | Never in Roda's process; only as a part fetched on a yes (411), as the engine rule says |

**Conclusion:** EmulatorJS is quick to try and fine for old consoles, but it is a web wrapper around RetroArch, and
Roda can use RetroArch or its cores directly. It is not the base for Spoke-Otium. Its one use here would be a short
trial in the Web page room (2806).

### The other projects

| Project | Licence | What it would be in Roda |
|---|---|---|
| RetroArch (libretro) | GPL-3.0 | The first engine: a part fetched on a yes, as QEMU and scrcpy are, started by Roda with a core and a game (`retroarch -L <core> <game>`). Full speed, shaders, save states, play over the network. Roda writes its settings file, so the person never meets RetroArch's own menu |
| libretro cores, hosted by Spoke-Otium itself | One licence per core | The later step: the libretro interface is a small C interface, so Otium could be the front end and show the game in the Games room's own look. Otium then does picture, sound, gamepads and save states itself, and takes a licence that fits the cores it loads |
| ares | ISC | An accurate emulator for many consoles under a permissive licence: the one whose code could sit close to Roda |
| Dolphin, PCSX2, PPSSPP, RPCS3, mGBA | Mostly GPL | The only way to GameCube and newer. Roda finds them on the PC and starts games through them, as it does with Steam (2236B); fetching them as parts is a question (2803) |
| Playnite | MIT, C# and WPF | Not an emulator. A model for reading the Epic, GOG and Xbox libraries (2236B's Later line) and for the start line of each emulator |
| libretro-database and libretro-thumbnails | To check before use | Names a game file from its checksum and gives its cover, so console games look like the Steam ones in the library |

### Licences, checked 12 Dec 2026

Read on 12 Dec 2026 from each project's own repository (GitHub's licence record and, where GitHub could not name the
licence, the licence file itself) and, for the cores, from the licence line in libretro's own core list
(libretro/libretro-core-info, MIT). This is a reading of the texts, not legal advice. What was said from memory
earlier the same day held: Snes9x, Genesis Plus GX and FBNeo do not allow commercial use, and DuckStation allows no
changed copies. Roda never ships game files or a console's own system files (BIOS); those are the person's.

**The programs.** Free to fetch and start as a part: every row except DuckStation.

| Program | Licence | Note |
|---|---|---|
| RetroArch | GPL-3.0 | The engine proposed in 2800A. Own process only |
| ares | ISC | Permissive: the one multi-console emulator whose code may sit inside an Apache project |
| mGBA | MPL-2.0 | Usable as a library with its notice, as LibreHardwareMonitorLib is in Spoke-Sincere |
| Cemu (Wii U) | MPL-2.0 | The same |
| Dolphin (GameCube, Wii) | GPL-2.0 or later; the whole fits GPL-3.0 | Per-file licences |
| PCSX2 (PlayStation 2) | GPL-3.0 | |
| PPSSPP (PSP) | GPL-2.0 or later | With a BSD notice for parts of the PSPSDK |
| RPCS3 (PlayStation 3) | GPL-2.0 | |
| melonDS (DS) | GPL-3.0 | |
| Azahar (3DS) | GPL-3.0 | |
| Flycast (Dreamcast) | GPL-2.0 | |
| xemu (Xbox) | GPL-2.0 | Built on QEMU |
| Xenia (Xbox 360) | BSD 3-clause | Last change February 2026 |
| Vita3K, shadPS4 | GPL-2.0 | |
| MAME | GPL-2.0 or later as a whole | "MAME" is a registered trademark |
| Mesen 2 | GPL-3.0 | Its repository was archived (read-only) when read; last change June 2026 |
| DuckStation (PlayStation) | CC BY-NC-ND 4.0 | **Not for Roda to pass on.** No commercial use, no changed copies; its README counts "pre-configured settings and packages" as changes. Roda may start a copy the person installed themselves, and nothing more. SwanStation (below) is the fork from before this licence |
| EmulatorJS | GPL-3.0 | The check above |
| Sunshine, Moonlight | GPL-3.0 | Game streaming (2578A) |
| Playnite | MIT | Code may be used with its notice |

**The libretro cores, one or two per console.** "Free" means free to use, share and change, also for money.

| Console | Free cores | Cores that do not allow commercial use |
|---|---|---|
| NES | Mesen (GPL-3.0), FCEUmm and Nestopia (GPL-2.0) | - |
| Super Nintendo | bsnes (GPL-3.0) | Snes9x ("for non-commercial purposes"; "freeware for PERSONAL USE only") |
| Game Boy, Game Boy Color | SameBoy (MIT/Expat), Gambatte (GPL-2.0) | - |
| Game Boy Advance | mGBA (MPL-2.0) | - |
| Master System, Game Gear, Mega Drive, Mega CD, 32X | BlastEm (GPL-3.0) | Genesis Plus GX and PicoDrive ("may not be sold, nor ... used in a commercial product or activity") |
| Nintendo 64 | Mupen64Plus-Next, ParaLLEl N64 (GPL-2.0) | - |
| PlayStation | Beetle PSX HW, PCSX ReARMed (GPL-2.0), SwanStation (GPL-3.0) | - |
| Saturn | Beetle Saturn, Kronos, YabaSanshiro (GPL-2.0) | - |
| Nintendo DS | melonDS DS (GPL-3.0 or later), DeSmuME (GPL-2.0) | - |
| PSP | PPSSPP (GPL-2.0 or later) | - |
| Dreamcast | Flycast (GPL-2.0) | - |
| Arcade | MAME (GPL-2.0 or later) | FBNeo (no profit, and no asking for donations for a project that uses its code); MAME 2003-Plus (the old MAME licence) |
| PC Engine | Beetle PCE (GPL-2.0) | - |
| Atari 2600, 5200, 7800, Lynx, Jaguar | Stella, a5200, ProSystem (GPL-2.0), Handy (zlib), Virtual Jaguar (GPL-3.0) | - |
| 3DO | - | Opera (LGPL with non-commercial parts) |
| Neo Geo Pocket, WonderSwan, Virtual Boy | Beetle NeoPop, Beetle WonderSwan, Beetle VB (GPL-2.0) | - |
| DOS, Amiga, C64, MSX, ZX Spectrum, ScummVM | DOSBox-Pure, PUAE, VICE, blueMSX (GPL-2.0), Fuse, ScummVM (GPL-3.0) | - |

**The lists of games and covers.**

| List | Licence | For Roda |
|---|---|---|
| libretro-database | CC BY-SA 4.0 | Usable with credit; a changed copy of the list must be shared under the same licence. Roda's code is not touched by that |
| libretro-thumbnails | None stated | The pictures are the publishers' cover art. Roda can fetch a cover for a game the person has, on their yes; it never ships them |

**What follows.**

- Every console in the plan has a free core except 3DO, so 2802A (only cores whose licence allows free use and
  sharing) costs little: bsnes in place of Snes9x, BlastEm in place of Genesis Plus GX, MAME in place of FBNeo. Not
  tried: how well BlastEm handles Mega CD and 32X games.
- The non-commercial cores are not forbidden to a free Roda that fetches them on a yes, but they would bind Roda
  later: no paid version or paid support with them inside, and FBNeo's licence also forbids asking for donations.
- GPL engines stay programs of their own (the engine rule). Only ares, mGBA, SameBoy, Handy, Cemu, Xenia and Playnite
  have licences that let their code sit in an Apache-licensed Spoke; a Spoke-Otium that loads GPL cores itself (step
  E6) would take the GPL.
- DuckStation is out as a fetched part (2803); PlayStation goes through the libretro cores.

### ares against RetroArch (checked 12 Dec 2026)

The owner, 12 Dec 2026: "check if an ares libretro core exists- Or if Ares is the better choice".

**No ares libretro core exists.** libretro's core list has none (only bsnes and higan cores for the Super Nintendo),
no repository for one was found on GitHub, and the request in ares's own tracker (issue 1375, "libretro target
support") has been open since 2024 with no work on it. ares does not need one to be used: it is a program that can be
started with a game.

| Point | ares | RetroArch with cores |
|---|---|---|
| Licence | ISC for the whole, with BSD notices for a few parts. May be shipped inside Roda's installer, and its code may sit in a Spoke | GPL-3.0, and one licence per core. A fetched part only |
| Consoles | NES, Super Nintendo, Game Boy, Game Boy Color, Game Boy Advance, Master System, Game Gear, Mega Drive, Mega CD, 32X, N64, PlayStation, Saturn, PC Engine, Neo Geo, Neo Geo Pocket, WonderSwan, Atari 2600, ColecoVision, MSX, ZX Spectrum and a few more | The same and more: Nintendo DS, PSP, Dreamcast, arcade, DOS, Amiga, C64 |
| Started by Roda | `ares --kiosk --fullscreen --system <name> --settings-file <path> <game>`; any setting can be given on the line. One program, one settings file | `retroarch -L <core> <game>`, a settings file, and a core to fetch and choose per console |
| Speed | Its README: it trades speed for clear code. Heavier on the processor, most of all for N64, PlayStation and Saturn | Faster cores to choose from for weak PCs |
| Extras | Save states, shaders. Not found: play over the network, achievements | Play over the network, achievements, rewind, many shaders |
| State | Release v148 of 30 May 2026, builds for Windows x64 and ARM64, about 520 open issues | Changed daily |

A first trial is below. Still not tried: ares on a room's screen, how well its PlayStation and Saturn parts run
games, and its speed on an ordinary PC.

**Conclusion:** ares is the better first engine for the consoles it covers. It removes the licence puzzle (no cores to
pick, no non-commercial ones, Mega CD and 32X included), it can come with Roda with nothing to fetch (MSJW), and it
is the one engine whose code could later run inside Spoke-Otium under a permissive licence (step E6). RetroArch stays
as the second part, fetched on a yes, for what ares lacks. This is option D of 2800. (Later the same day the owner set
RetroArch aside until further notice; see the questions below.)

### ares tried in the test VM (12 Dec 2026)

ares v148 (x64) in the Hyper-V VM `Roda-Test`: Windows 11 IoT Enterprise LTSC, 4 processor cores, 4 GB, no graphics
card (Hyper-V's basic video, OpenGL 1.1 only), no sound device, Explorer as the shell (Roda is not installed in it).
The games were the 240p Test Suite v0.23 (GPL-2.0) for NES, Game Boy and Game Boy Advance. ares was started by a
script, as Roda would start it; the screen was read from the host.

| Point | What happened | What Roda must do |
|---|---|---|
| Start | The window was up 0.1 to 1.7 s after the start (0.2 s most times) | Nothing |
| Kiosk and full screen | The picture fills the screen with no title bar, menu or status bar, and covers the taskbar. An ordinary ares window with a title bar sits hidden behind it | Keep the hidden window out of the window list |
| Focus | ares does not take the focus when another program starts it. Given the focus by the starter, it keeps it | Give ares the focus after the start |
| Video | With its own choice (OpenGL 3.2) ares crashed on this PC (0xC0000005) and did not fall back. With Direct3D 9.0 it ran | Choose the video driver; start again with Direct3D when the first start dies |
| Sound | No sound device: one line of warning, and ares ran on | Nothing |
| Settings file | `--settings-file` is read and is written at a clean exit; its folder must exist. A file written from outside, with the video driver in it, was obeyed. `--setting` on the line holds for that run only. ares also writes a small file of window positions beside `ares.exe` | Write the settings file; keep ares in a folder it may write to |
| Keys and buttons | Nothing is mapped from the start: every button of every pad is empty. Keyboard bindings written into the file (`0x1/0/<key number>` on the pad's lines, the key's number being its place in the key list of ares's source) work: the arrow keys and two buttons reached the game in kiosk and full screen, and moved the test's menu. A first try failed because the numbers were counted wrongly, not because of ares | Write the bindings for the keyboard. A controller's bindings carry the controller's own name and are not tried |
| Closing | A close message to the window with the title ends ares cleanly (exit code 0, settings saved). A close message to the picture's window does nothing | Close the titled window; kill only after a wait |
| The console's name | Without `--system`, a `.gb` file gave "Multiple possible game types detected" and ares ended | Always name the console |
| A missing system file | Game Boy Advance: "firmware is missing or invalid. Game Boy Advance - BIOS (World) is required to play this game", written to its output; no window stays up | Check for the file before the start (2804A) |
| Exit code | 0 in both failures above | Read ares's output, never the exit code |
| Speed | The NES test ran at about 230 pictures a second, close to four times too fast, using 140 to 150 % of one core, 88 MB and 15 threads. With no sound device nothing held it to the console's own speed | Make sure the speed is held when there is no sound device; measure the heavier consoles on an ordinary PC |

Not tried: a controller, sound, saves and save states, any console past the NES running a game (Game Boy needs its
name given, Game Boy Advance its system file), and ares on a room's screen.

**What it means:** Roda can start and stop ares as planned, and kiosk mode shows nothing of ares's own interface.
Four things ares leaves to Roda: the video driver, the focus, every key and button binding, and the speed when there
is no sound device. The keyboard is proven; a controller is the part of input still to try.

### The plan (steps, not cards)

| Step | What | Where | Notes |
|---|---|---|---|
| E1 | Find the games (2801A): Roda asks once for a games folder and remembers it, more can be added; each file named from its checksum, with its console and cover | Spoke-Otium | Covers are fetched on a yes, never shipped (the licence check above) |
| E2 | Console games in a library of their own in the Games room, behind a "Steam · Consoles" switch, with a shelf per console (2805C, then B); a game is selected and started as a Steam one is (2240B) | Roda | Decided 12 Dec 2026 from mockups |
| E3 | The engine (2800D): ares, downloaded separately on a yes (16 Dec 2026; first planned as coming with Roda), for the consoles it covers. No RetroArch until further notice; a game for a console ares lacks is shown as one Roda cannot start yet | Roda | MSJW: a console that needs its own system file is said so before the game starts, with a button to point at the file (2804A) |
| E4 | Starting a game: full screen on the Games room's screen, the gamepad working without setup, saves kept in the Roda folder (2770A) | Spoke-Otium | For ares, Roda writes the settings file, chooses the video driver, gives the focus, writes the bindings and holds the speed (the trial above). Not tried: a controller, and ares on a room's screen |
| E4, built | Spoke-Otium (github.com/Erlbon/Spoke-Otium, 12 Dec 2026): `AresLauncher` finds the console from the file, says when a needed system file is missing, writes ares's settings (keys, Escape to leave, saves, system files, the speed without sound), starts ares in kiosk mode and full screen, retries with Direct3D, gives the focus and reads ares's words; `otium.exe` starts a game from the command line | Spoke-Otium | Tried in the test VM: the NES test from an empty settings folder, keys, 62 pictures a second without sound, Escape; the Game Boy test; the Game Boy Advance test refused for want of its system file. The default keys are Roda's choice, not yet the owner's. Not tried: a controller, sound, saves |
| E5 | Newer consoles (2803A): find Dolphin, PCSX2 and the like on the PC and start games through them | Spoke-Otium | Fetching them as parts is a Later line |
| E1-E3, E5, built | 16 Dec 2026, in main through Roda PR #350 and Spoke-Otium PR #1. Spoke-Otium: `GameScanner` (folders, consoles from file type, disc marks or folder name; PS3/PS4 game folders), `GameNames` (86,259 names from libretro-database at commit cfa9937, CC BY-SA 4.0), `GameCovers` (libretro-thumbnails on GitHub, on a yes), `Emulators` (finds and starts eleven emulators). Roda: the Steam · Consoles switch, `ConsoleLibraryView`, the games-folder and covers lines in the Games menu, ares as the Spokes page's `ares` part | Both | Not tried: a running Roda, a controller, any emulator's command line, fetching ares from the Spokes page. Discs over 1 GB and compressed images are named from their file names. Vita, Switch and DuckStation are left out |
| A part of its own | 22 Dec 2026 (2670A replaced): Roda loads none of Otium's code. It starts `otium.exe` and reads its JSON (`OtiumClient.cs`; the commands are in Otium's README, "For Roda"): finding games, covers, checking a system file, starting a game and following it to its end, and the pads. Roda keeps what the person chose (`library.json`), Otium what it learnt about each file (`known-games.json`). A starting copy comes with Roda, newer ones through the Spokes page once Spoke-Otium has a release. Not in RodaPE | Roda, Spoke-Otium | |
| E6 | Later: Otium loads libretro cores itself and draws the game in Roda's own window | Spoke-Otium | Only after E1-E5 work; decides Otium's licence |

### Questions for the owner (2800-2806; all answered 12 Dec 2026)

2805 was answered from the mockups. The other six: the owner, 12 Dec 2026: "Yes, all recommended", to the recommended option of each, as listed to him.
Then, on RetroArch: the owner, 12 Dec 2026: "I think we can skip retroarch until further notice". So ares is the only engine for now; RetroArch as a second part, and
with it the choice of cores (2802), is a Later line. The consoles ares lacks (Nintendo DS, PSP, Dreamcast, arcade, DOS,
Amiga, C64) wait with it. Two things about ares are not tried, a controller and its speed on an ordinary PC; if either
turns out badly, the engine is asked about again.

| Question | Options |
|---|---|
| 2800 The first engine | **Answered: D, then without RetroArch until further notice: ares only.** A RetroArch as a fetched part · B EmulatorJS in a web view · C Otium's own libretro front end from the start · **D** (added 12 Dec 2026, now recommended) ares first, for the consoles it covers; RetroArch as a second part for the rest |
| 2801 Where the games are | **Answered: A.** **A** Roda asks once for a games folder and remembers it, more can be added · B a fixed `Games` folder in the Roda folder · C Roda searches the whole PC |
| 2802 Which cores Roda offers | **Answered: A, and set aside with RetroArch** (ares has no cores to choose). **A** only cores whose licence allows free use and sharing, one chosen per console by Roda · B every core RetroArch offers, the person chooses |
| 2803 Newer consoles (GameCube and later) | **Answered: A.** **A** found and started when the person has the emulator, one Later line for fetching them as parts · B fetched as parts now · C left out |
| 2804 A console's own system files | **Answered: A.** **A** Roda says before the first start which file is missing and takes it from a button, checked by checksum · B a settings page listing all of them |
| 2805 In the library | **Answered 12 Dec 2026: C, then B** (the owner: "This should be relatively simple it is C - then B."). Console games get a library of their own beside Steam's, behind a "Steam · Consoles" switch; inside it, a shelf per console. Read as: C for where they live, B for how they are laid out there. The options were A the same library as Steam with the console's name on each · B a shelf per console · C a library of their own. Mockups: https://claude.ai/artifact/WWfFmxVSBR29m716NiZC8g (the recommendation was A) |
| 2806 A trial of EmulatorJS in the Web page room | **Answered: A, no** (the ares trial answered what it would have). **A** no, go straight to E1 · B yes, a short trial to see old games in a room, thrown away after |

## 3ap. Decided: Roda as the shell fails gracefully (12 Dec 2026, cards 2810-2854)

The owner, 12 Dec 2026, after the screen grabber's picker showed "Restart Roda?" for the whole shell: "if a screen grabber
fails, why should the system panic?", and "I want actionable tasks to make it more robust, for when we use it as a
shell. It has to fail gracefully, and there must be a minimum viable part left." The design, with the inventory of
parts, the minimum part, the failure ladder and the threat model with its evidence, is in `docs/shell-robustness.md`;
"A1", "E1" and the like below are its findings.

**Decided 12 Dec 2026** (the owner picked option A on each of the eight questions, as worded at the top of
`docs/shell-robustness.md`; he chose the direction and has not seen mockups, so how each new thing is drawn still
goes on a decision page with mockups before it is built):

| Card | Decided | Built by |
|---|---|---|
| 2810A | When Roda cannot stay up, **Roda's own rescue panel** takes the screen, drawn by the watchdog: Start Roda again, Start with extras off, Run a program, Task Manager, Explorer for now, Sign out, Restart, Shut down, Show what happened. Explorer starts by itself after half a minute with no choice made | 2839, 2840, 2841 |
| 2811A | Safe mode is **Roda's own two bars as usual with the extras missing**, and one plain line on the menu bar ("Extras are off") that opens "Start everything again" and "Show what happened" | 2838 |
| 2812A | An error in a part is **one plain sentence and a button** ("Show what happened"); the technical text only behind the button. A waiting alert puts a mark on the panel button. "Switched off" and "Roda started again" count as urgent, so they pass the manual do not disturb | 2832, 2835, 2836 |
| 2813A | While the screen is presented, **Roda holds alert text by itself** when Windows reports a presentation or a fullscreen program, and a "Presenting" switch in the panel does it by hand; only the mark on the panel button shows | 2850 |
| 2814A | After two sign-ins in a row that ended in Explorer, **Roda starts with its extras off** and says so | 2839 |
| 2815A | The developer channel shows **a mark on the menu bar while it is on**, and is off again at the next start unless "Keep on" is ticked | 2851 |
| 2816A | `Roda.exe /quit` and the developer channel's quit, while Roda is the shell: **Roda ends and the rescue panel takes its place** | 2842 |
| 2817A | **RodaPE gets the watchdog and safe mode too**, with Ianitor's own tools in place of Explorer as the last step; Ianitor is told | 2852 |

**The work cards (2820-2854) are in build order.** The first cards give the most safety for the least work. The ones
that build an answer above are decided with it; the rest are fixes found by the review, proposed in this order and
not scheduled until the owner says so. Every card builds on the branch
`fix/errors-in-panel` (errors told in the status panel, named exit codes), which must be merged first. Sizes: small is
about a day, medium a few days, large a week or more. Every test is run in the `Roda-Test` VM with Roda as the shell
(`docs/vm-shell-test.md`), never on a PC in use.

**Built 14 Dec 2026 (the watchdog's side and safe mode's core, not yet run in the `Roda-Test` VM):** 2827 (the watchdog asks Roda's windows for an answer every 5 s and ends a Roda that is silent for about 20 s, outside its first minute: `HangWatch`), 2829 (the watchdog's own memory of the session's ends; `RestartGuard` is still used by Roda's own restart on errors and is not removed yet), 2838 (core only: `/safe=true` leaves out the desktop, the extras of the menu bar, both panels, rooms, clipboard, grabber, Spokes' starts, both pipes, the menu bar's hot keys and themes from the data folder; the part list, "Extras are off" line and `/ctl parts` are not built), 2839 (the ladder: second end within five minutes or fifth in a session starts `/safe=true`; safe mode ending within five minutes goes to Explorer with today's message box, not yet the rescue panel; two sign-ins in a row that ended in Explorer make the third start in safe mode, 2814A). Still waiting for mockups: the "Extras are off" line, the rescue panel, the marks. No clock shows in safe mode: the desktop build's clock is the status panel's.

### First: make what exists true

| Card | What to build | Where | Size | Waits on | Test in the VM |
|---|---|---|---|---|---|
| 2820 | **The VM round for the exit paths.** No code. Run round Z as written, then add and run: Roda ending with each exit code (0, 1, 3, 4) and what Windows' own shell restart does with each; a kill during a restart; an ordinary restart (A1); `/quit` as the shell (A2); a quoted `Shell` value (E8). Write the results into `shell-gap-analysis.md` and correct the cards below where Windows behaves otherwise | `dev/vm-shell-test/Test-RodaShell.ps1` (round Z), `docs/vm-shell-test.md` | small | The `Roda-Test` VM; `fix/errors-in-panel` merged | It is the test. Done when each row of round Z and each added case has a verdict. **18 Dec 2026, partly done:** exit codes 0, 1, 3, 4, a kill, A1 and A2 have verdicts in `shell-gap-analysis.md` ("VM round 2820"); still open: round Z as written, a kill during a restart, E8 |
| 2821 | **An ordinary restart keeps its watchdog** (A1). A restart on purpose ends with the "restarting" code, as a restart after an error does, so the watchdog follows the new copy instead of stopping | `RodaApplication.RestartRoda` and `OnExit`, `ExitCodes`, `Watchdog.Run` (`src/Roda`) | small | 2820 (what Windows does with a code other than 1) | Restart Roda from the menu with Shift, then kill the new copy: it comes back. Before the fix it does not |
| 2822 | **The watchdog follows only a real Roda** (A7). After an unexpected end it follows only a process that runs from its own folder and holds Roda's single-instance name; `/ctl`, `/quit`, `/ai-state` and `/add-apk` copies are never taken for Roda | `Watchdog.WaitForOtherRoda` (`src/Roda/Watchdog.cs:170-188`) | small | - | Run `Roda.exe /ctl nosuch` in a loop, kill Roda: Roda comes back and stays watched (kill it again after a minute: it comes back again) |
| 2823 | **No end "on purpose" that leaves no shell** (A3, A4, E8). Names of Roda's own for the mutex and the events; each checked to be newly made, each in a try. A start as the shell that cannot take the name while no other Roda runs ends as "gave up". The `Shell` value is written quoted | `src/Roda/Program.cs:30`, `:119-122`, `:326`; `Watchdog.cs:27`, `:97-98`; `QuitSignal.cs`; `ApkSignal.cs`; `ShellSwitch.cs:53-55`; `Installer/Roda.nsi:118` | small | 2820 for the quoted value | A test program holds a mutex named "Roda", then sign in: today an empty screen; after the fix Roda starts, or the ladder runs |
| 2824 | **Each bar and the desktop start in their own guard** (A8, A9). An optional part that fails at start is left off with an alert; a core part that fails ends Roda as "gave up", so the watchdog's rule applies instead of an error box in a loop. A settings file that reads as nothing counts as unreadable | `RodaApplicationInitializationService.SetupWindowServices` (`src/Roda/RodaApplicationInitializationService.InitializationRoutines.cs:93-108`); `MenuBarWindowService.OpenWindow`; `TaskbarWindowService.OpenWindow`; `src/Roda.Common/SettingsFile.cs:94-117` | small | - | Set the wallpaper to a broken file and sign in: bars come up, the desktop is off with an alert. Write `null` into settings.json: Roda starts with the backup or defaults |
| 2825 | **The search helper no longer runs as administrator from a folder the user's programs can write** (E1, the most serious finding). The step that already asks for administrator rights copies `RodaSearchHost.exe` to a folder only administrators can write, checks the copy, and points the sign-in task there; an update of Roda offers to renew it the same way | `Spokes/Spoke-Indago/src/Indago.Host/LogonTask.cs`, `Indago.Engine/HostControl.cs`; `Installer/Roda.nsi` (uninstall removes it) | medium | - | Turn fast search on, replace the helper in Roda's folder with another program, sign out and in: the replacement must not run elevated |
| 2826 | **A fault switch for tests.** In the developer channel only: `fault kind=ui` (an error on the UI thread), `pool`, `timer`, `hang seconds=N`, `exit code=N`, `kill`, and later `part=<name>`. Every later card is tested with it | `src/Roda/ControlCommands.cs`; never in RodaPE | small | - | Each kind does what it says; with Developer channel off the command does not exist |
| 2827 | **A hung Roda is noticed** (A5, B1; builds card 934). The watchdog asks Roda's bar windows for an answer every five seconds, with a time limit; no answer for about twenty seconds, outside the first minute after a start, and it writes which window was silent, ends Roda and applies the crash rule | `src/Roda/Watchdog.cs`; the windows are found by class and process | medium | 2826 | `fault kind=hang seconds=60`: within half a minute Roda is back, and the watchdog's log names the hang. A 10 s hang is left alone |
| 2828 | **The watchdog runs beside Explorer too** (A10). There it puts Explorer's taskbar back at once and starts Roda again once; a second end within five minutes leaves Explorer alone with one message (built 14 Dec 2026: `/beside=true` on the watchdog; an end on purpose leaves Explorer alone; no rescue panel, no Explorer start and no sign-in history there; the message asks "Show what happened?") | `Watchdog.BeforeShellStart` (`Watchdog.cs:68-93`); `TaskbarNote` | small | 2822 | Roda beside Explorer, `fault kind=kill`: the taskbar is back within seconds and Roda returns |
| 2829 | **The watchdog remembers the session** (A6, A11). The times of unexpected ends are kept in the watchdog's memory; a second within five minutes, or five in one session, is the next rung. `RestartGuard`'s file in the temp folder goes (built 14 Dec 2026: the watchdog's rule was already in; now a restart after an error ends with exit code 7, which the watchdog counts as an unexpected end, and `RestartGuard.cs` is gone. A render-thread failure restarts Roda by itself only while a watchdog is watching; in RodaPE the error box is shown until 2817A/2852 gives it a watchdog; beside Explorer there is one since 2828) | `Watchdog.Run`; `src/Roda/RestartGuard.cs` (removed); `RodaApplication.xaml.cs:313-323` | small | 2821 | `fault kind=kill` every two minutes: the third time Roda does not simply restart again (Explorer today, safe mode after 2839) |

### The parts and the ladder

| Card | What to build | Where | Size | Waits on | Test in the VM |
|---|---|---|---|---|---|
| 2830 | **A list of parts, and a guard** (built 14 Dec 2026 as `Part.cs` in `Roda.ActionCentre`: the list holds seven known parts, only the screen grabber has Recover, Stop and Start; `/ctl parts`, `fault part=<name> kind=ui|pool|timer`; the tray, rooms and AI states are not parts yet). Each optional part registers a name in plain words, `Start`, `Stop` and `Recover` (close its windows, let go of capture and hooks, reset its state), and has a state: on, off after errors, off in safe mode. `Part.Guard(...)` wraps a handler, a timer tick, a task and an `async void`, and reports to the part. First parts: the screen grabber, the tray, the desktop, the status panel, search, rooms, machines, the AI states | New in `src/Roda.Application` (no WPF, tested); registered from `MenuBarExtensionsShellExtension`, `DesktopManager`, `AiStateChannel`; replaces the namespace table in `ErrorReport` | medium | `fix/errors-in-panel` merged | Unit tests for the states. In the VM: `/ctl parts` lists every part and its state |
| 2831 | **An error nobody caught goes back to its part** (rung 2; C2, C3; built in part 14 Dec 2026: the handler finds the part and resets it, the grabber's Recover starts its grabber and keys over; closing an open picker or frozen picture is in the Fanum spoke and not done). The global handlers find the part (the guard's own mark first, then the stack) and call its `Recover` before any alert is posted. The grabber's Recover closes the picker and the frozen picture, clears its busy mark and checks its keyboard hook | `RodaApplication.xaml.cs` (both handlers on the in-flight branch); `src/Roda.MenuBarExtensions/ScreenGrabService.cs`; `Spokes/Spoke-Fanum/src/Fanum.Engine/ScreenGrabber.cs`, `GrabKeyWatcher.cs` | medium | 2830, 2826 | `fault part=grabber kind=ui` while the picker is open: the picture goes away, an alert says the grabber is ready again, and the next Print Screen works |
| 2832 | **A part that keeps failing is switched off** (rung 3; built 14 Dec 2026 for the screen grabber; its menu line is not greyed yet). Three unhandled errors from one part in ten minutes, or a failed Recover: the part is stopped, its menu line greyed with the reason, and an alert that stays offers "Start again" | The part list (2830); the status panel's alert | small | 2831 (2812A answered; the sentences are the owner's to word) | `fault part=grabber kind=timer` three times: the grabber is off, the rest of Roda untouched; "Start again" brings it back |
| 2833 | **The known unguarded places.** One guard in the hot-key dispatch (B4); the tray's handlers, with the null check and text cut to a length (B3); the six `async void` methods with no try; clipboard writes (B6); the Places menu built off the UI thread with a time limit (B5); a time limit per icon and a fresh worker after a miss (B2); the wallpaper decoded at screen size off the UI thread (B7); time limits on choco, winget and the elevated helper (E6) | `src/Roda.Common/HotKeyManager.cs:19-37`; `src/Roda.MenuBarExtensions/SystemTray.xaml.cs:79-123`, `SystemTrayIcon.xaml.cs:151-217`; `src/Roda/SendToAi.cs:240`, `:291`; `src/Roda.ActionCentre/ActionCentreHost.Clock.cs:180`, `:210`, `:233`; `src/Roda.MenuBar/MenuBar.xaml.cs:553`; `src/Roda.AppGrabber/ApplicationInfo.cs:194-226`; `src/Roda.DynamicDesktop/Desktop.xaml.cs:465-470`; `src/Roda.Programs/ProgramsService.cs:195` | medium (can be split by file) | 2830 | A program that holds the clipboard open, then Copy on a desktop file: a plain line, no error. A mapped drive that is gone: the menu bar still comes up at sign-in |
| 2834 | **A lock that fails says so** (F1). Roda calls Windows' lock itself, checks the answer, and on a failure shows it at once in the middle of the screen with what to do (Ctrl+Alt+Del) | `src/Roda/Commands/LockCommand.cs:15-19` | small | - | Switch locking off by policy (`DisableLockWorkstation`), press Lock: the message shows. With it on: the PC locks |
| 2835 | **Error alerts in plain words** (G1, G5; built 14 Dec 2026: the alert sentences with the part list (2830-2832); `ErrorReport.Details` and the crash note show the account folder as `~`; the "Restart Roda?" box shows the plain sentence and where `last-error.txt` is, not the message and stack; the window titles are gone from the bar's, the title-bar pin's and the search's warnings, and from one debug line; the box has no "Show what happened" button, as a Windows message box cannot hold one). One sentence and "Show what happened"; the technical text, with the account folder shown as `~`, only behind the button. Window titles leave the log's warnings | `ErrorReport.ToAlert` (in-flight branch); `RodaApplication.xaml.cs:286-302`; `src/Roda.Taskbar/RodaBar.xaml.cs:624` | small | - (2812A answered) | `fault kind=ui`: the alert shows no path and no stack; the button shows both |
| 2836 | **A waiting alert shows on the menu bar** (G3; built 14 Dec 2026, 3054A: a dot on the arrow). A mark on the panel button while an alert has not been seen; "switched off" and "Roda started again" count as urgent | `src/Roda.MenuBarExtensions/ActionCenter.xaml`, `BarButtonItem.cs`; `src/Roda.ActionCentre/DndPolicy.cs` | small | A decision page with mockups of the mark (2812A answered) | With the panel closed, `fault kind=pool`: the mark appears and goes when the panel is opened |
| 2837 | **Alerts outlive a restart** (G4; built 14 Dec 2026: `AlertCenter.PersistErrorAlerts` keeps the error alerts not yet seen in `error-alerts.json` in the data folder, at most 20 and 64 KB, with `~` for the account folder; the next copy puts them back with the button "Show what happened", which opens the log folder because the details of the old error are not kept; opening the panel or dismissing one removes it from the file). Roda's own error alerts are written to a small file as they are posted and shown again by the next copy, with "Roda started again after an error" on top. With the panel off, the error goes to the box as today | `src/Roda.ActionCentre/AlertCenter.cs`; the Roda folder's data place (`Roda.Places.RodaFolder`) | small | 2831 | `fault kind=ui`, then `fault kind=kill`: after the restart both alerts are in the panel |

### The minimum part

| Card | What to build | Where | Size | Waits on | Test in the VM |
|---|---|---|---|---|---|
| 2838 | **Safe mode: Roda with its extras off.** `Roda.exe /safe` starts only the core: the menu bar with the Roda and Programs menus, the window bar, the clock, Win+R, the built-in theme, software drawing. No tray, desktop icons, panels, Spokes, rooms, hooks or pipes. One line says so and offers "Start everything again" and "Show what happened" | `src/Roda/Program.cs` (what is registered); the part list (2830); `RodaApplicationThemeService` | medium | 2830; a decision page with mockups of the line (2811A answered) | `Roda.exe /safe` as the shell: both bars, programs start, windows switch, sign out works; `/ctl parts` shows every extra off |
| 2839 | **The ladder in the watchdog** (rungs 5 and 6). A second unexpected end within five minutes starts Roda with `/safe`; safe mode ending within five minutes goes to the last step. Two sign-ins in a row that ended in Explorer: the third starts with `/safe` (2814A) | `Watchdog.Run` | small | 2829, 2838 (2810A, 2814A answered) | `fault kind=kill` twice: safe mode. Kill it again: the last step. Sign out and in twice with a Roda that cannot start: the third sign-in is safe mode |
| 2840 | **The watchdog as a small program of its own.** No WPF, none of Roda's libraries, built to start in a blink; it survives Roda's setup (the setup ends `Roda.exe`, not the watchdog) and starts Roda again after an update. The VM round (2820) settles whether it also becomes the program Windows starts as the shell | New project `src/Roda.Watchdog`; `src/Roda/Watchdog.cs` shrinks to starting it; `Installer/Roda.nsi:154`, `:170`; `ShellSwitch` | medium | 2829; 2820 | Rename `Roda.Common.dll` away and sign in: the watchdog still runs and reaches the last step. Run an update as the shell: Roda is back and still watched |
| 2841 | **The rescue panel** (F2; built 14 Dec 2026 as a window inside the watchdog copy of Roda.exe, three groups and the open windows in view, a click or key stops the count: 3050A, 3051A). Drawn by the watchdog with Windows' own controls when no Roda is running: Start Roda again, Start with extras off, Run a program, a list of open windows, Task Manager, Explorer for now, Sign out, Restart, Shut down, Show what happened; Ctrl+Alt+Del is named. Explorer starts by itself after half a minute with no choice made (2810A). 24 Dec 2026 (PR 630): it opens on top of the program in use and leaves that program the keyboard, lets Windows shut down, comes back when a shutdown is called off, and "Explorer for now" no longer brings a second Roda. Tried in the VM after `/quit`: Start Roda again, Run a program, Explorer for now, Explorer by itself, Shut down; the other buttons were not pressed | `src/Roda.Watchdog` | medium | 2840; a decision page with mockups of the panel (2810A answered) | Reach the last step (2839): every button does what it says, with Roda's files renamed away |
| 2842 | **An end on purpose as the shell** (A2, H3; 2816A; built 14 Dec 2026 in `Watchdog.Run`). After `/quit` or the developer channel's quit, Roda ends and the watchdog shows the rescue panel. One end has no panel: when Roda closes to move its own folder, the window that moves it starts Roda again (`Watchdog.EndWithRoda`, 24 Dec 2026) | `src/Roda/QuitSignal.cs`; `ControlChannel.cs:184`; `Watchdog.Run` | small | 2841 | `Roda.exe /quit` as the shell: the rescue panel shows, never an empty screen |

### Rights, pipes and updates

| Card | What to build | Where | Size | Waits on | Test in the VM |
|---|---|---|---|---|---|
| 2843 | **The programs helper checks what it is asked** (E2). It accepts only a source and a package that Roda's own list or an installed program names, refuses names that begin with a dash, writes its result only into Roda's own folder, and lives in the administrator-only folder of 2825 | `src/Roda.Programs.Elevated/Program.cs:20-52`; `src/Roda.Programs/ProgramsService.cs:170-198` | medium | 2825 (the folder) | Start the helper by hand with a made-up package and a result path in the Windows folder, say yes: it refuses both |
| 2844 | **Elevated starts by full path** (E3). Windows' own tools by their System32 path; choco and winget found in fixed places by the helper, not through the caller's environment; the W11PPI switch moves from an elevated `Roda.exe` into the helper | `src/Roda.Common/SystemPower.cs:87-90`; `src/Roda.Machines/HyperV.cs:246-248`, `Whpx.cs:35-42`; `Spokes/Spoke-Capio/src/Capio.Engine/Managers`; `src/Roda/W11ppiPanelSwitch.cs`; `src/Roda.DynamicDesktop/InfoStamp/InfoStampService.cs:314` | small | 2843 | A `powercfg.exe` planted in a folder early on the search path is not the one that runs elevated |
| 2845 | **Limits on the pipes** (D1, D2, D4, D5, and D3's reader). AI states: a two-second read limit, eight connections at most, a rate limit per client. Developer channel: a read limit. Search: read limits both ways, "stop" only from an elevated caller, the helper claims its pipe name as the first instance, and Roda checks who serves the pipe | `src/Roda/AiStateChannel.cs:206-246`; `ControlChannel.cs:142-171`; `Spokes/Spoke-Indago/src/Indago.Host/Program.cs:95-160`, `Indago.Engine/SearchPipe.cs:56-66` | small to medium | - | A test client opens fifty connections to each pipe and says nothing: Roda's panel, search and AI marks keep working |
| 2846 | **Roda's folder: a folder that is already there is checked** (E7). Before running a program from it, Roda checks that this user or an administrator owns it and that no other account may write there; otherwise it refuses and says why | `src/Roda.Machines/RodaDrive.cs:42-90`; `src/Roda.Common/Spokes/PartState.cs` | small | - | A second account makes the QEMU folder first and puts a program in it: Roda refuses to run it and names the folder |
| 2847 | **Updates: checked at the moment of running, and a part's update can fail safely** (E4, E5). The setup is hashed again from a handle kept open until it starts; a part's old files are renamed aside, not deleted, until the new ones are in. The signer check is switched on when signing arrives (3x) | `src/Roda/Updates/RodaUpdater.cs:142`; `src/Roda/SettingsUpdatesPanel.cs:208-230`; `src/Roda.Common/Spokes/PartState.cs:214-239` | small | - | Swap the downloaded setup while the dialog is open: it does not run. Lock a file in a part during its update: the old part still works |
| 2848 | **An update that can be undone** (A12). The new version is put in a folder of its own beside the old; the watchdog starts the new one, and goes back to the old one by itself if the new one cannot stay up; the old folder is removed after a day of running well | `Installer/Roda.nsi`; `src/Roda/Updates/RodaUpdater.cs`; `src/Roda.Watchdog`; card 2774B (Roda in its own folder) decides where | large | 2840; fits with 2774B | Install a build that fails at start over a good one, as the shell: the good one is running again within a minute, with an alert |
| 2849 | **Themes only from where they belong** (C5, H1). The theme's name may hold no path; safe mode and RodaPE load themes only from beside `Roda.exe` | `src/Roda/Services/RodaApplicationThemeService.cs:292-322`; `Spokes/Spoke-Indago/src/Indago.Find/FindTheme.cs:52-71` | small | - | A `Theme` value with `..\` in settings.json is ignored and logged |
| 2850 | **Alerts held while presenting** (G2; 2813A; built 14 Dec 2026, 3055A: the Presenting button, Windows' presentation state). Windows' presentation and fullscreen states set the switch that already exists; a "Presenting" switch in the panel | `src/Roda.ActionCentre/AlertCenter.cs:131`; `src/Roda.MenuBarExtensions/MenuBarExtensionsShellExtension.cs:144-152`; the panel | medium | 2836; a decision page with mockups of the switch (2813A answered) | In presentation mode, `/ctl alert` with a red alert: only the mark shows |
| 2851 | **The developer channel shows that it is on** (D3; 2815A; built 14 Dec 2026, 3056A: the amber tag, "Keep on"; since 21 Dec 2026 a slowly pulsing amber icon instead of the words, the look the coming microphone and camera icons take too). A mark on the menu bar while the channel is on; the channel is off again at the next start unless "Keep on" is ticked | `src/Roda/ControlChannel.cs:111-140`; the menu bar | small | The mark's drawing, on the same page as 2836's | Tick Developer channel: the mark shows; after a restart the channel is off unless "Keep on" was ticked |
| 2852 | **RodaPE** (H1, H2, H4). The stick is the drive RodaPE started from, never a fixed disk found by a file name; the watchdog and safe mode go into RodaPE, with Ianitor's own tools in place of Explorer as the last step (2817A); Ianitor is told, and what restarts Roda in the PE today is written down | `src/Roda.Common/RodaStick.cs:27-48`; `src/Roda.Common/Settings.cs:41-44`; the Ianitor handover | medium | 2838, 2840; Ianitor | In a RodaPE VM with a second disk that holds `ianitorpe\stick.id` and a settings file: that file is not read |

### Out of the shell

| Card | What to build | Where | Size | Waits on | Test in the VM |
|---|---|---|---|---|---|
| 2853 | **The screen grabber as a program of its own** (C1, C2; built 22 Dec 2026, 3ai: it is kept running instead of started on the key, since the hook lives in it and a grab must not wait for a start). Roda keeps the grab keys' registration, the camera menu and the grabs' place in the status panel; the picker, the hook, the text reader and the clipboard work run in Fanum's own program, started on the key. A fault there never reaches the shell | Spoke-Fanum (a new executable beside `Fanum.Engine`); `src/Roda.MenuBarExtensions/ScreenGrabService.cs`, `ScreenGrabMenu.xaml.cs`; `src/Roda/SendToAi.cs` | large | 2831 (shows how often it is needed); Spoke-Fanum's own repository | End Fanum's process while its picker is open: Roda's bars never flinch, the picture goes away, the next grab works |
| 2854 | **Other programs' shell extensions out of the shell** (B1, B2). First measure: the crash notes and hang notes (2827) say how often another program's module is named. Then a helper program that shows right-click menus and fetches file icons and thumbnails; the shell asks it, with a time limit, and starts a new one when it dies | New helper; `src/Roda.DynamicDesktop/Desktop.xaml.cs:223`, `DesktopIcons.xaml.cs:252`; `src/Roda.MenuBar/StacksScroller.xaml.cs:229`; `src/Roda.AppGrabber/ApplicationInfo.cs` | large | 2827; a month of notes | Install a shell extension made to crash and one made to hang; right-click a desktop icon: the menu fails or is late, Roda stays up |

## 3aq. Decided Yes: the Machines panel (13 Dec 2026, cards 2910-2937)

The owner asked for a critical review of the Machines menu and its windows (13 Dec 2026). His own verdict on making a QEMU machine as a novice was "byzantine", not MSJW. The answers below came in chat and on three decision pages kept outside the repository; his words are quoted where they carry the decision. **Slice 1 was built on 13 Dec 2026** (the rows marked "Built, slice 1" below) and **slice 2 the same day** (rows marked "Built, slice 2"; the rest is not built). Slice 1 was checked by unit tests, a full Release build and an off-screen picture of the panel in light and dark; slice 2 by unit tests and a Release build only. No live Roda was run for either, so what a click does in the real menu bar is not seen yet. What the cards say about the time before comes from reading the code on main (`bed00d83`) and this roadmap. The cards were first claimed in the handover as 2874-2901 and moved to 2910-2937 the same day (see "Old numbers" below); the three decision pages and the owner's answers use the old numbers. 2910 was closed by 2929D and 2916 by his rule below, so neither is a card.

**Overtakes** (the older rows stay, as history): 1930A (the menu's sections: now the panel's boxes, and WSL is not a section of its own), 1951B (folders: now tags, 2932A), 2121A ("their own group": now lines in Outgoing connections), 1948B ("New machine from a disk or disc...": now 2911A), 1947A (one list with an engine tag: kept, as the Virtual machines box). 2572A and 2921A are one feature.

**Old numbers** (13 Dec 2026, renumbered because main's cards 2880-2909 used the same numbers; new = old + 36, letters unchanged): 2874 → 2910, 2875A → 2911A, 2876A → 2912A, 2877A → 2913A, 2878A → 2914A, 2879A → 2915A, 2880 → 2916, 2881A → 2917A, 2882A → 2918A, 2883A → 2919A, 2884A → 2920A, 2885A → 2921A, 2886B → 2922B, 2887A → 2923A, 2888C → 2924C, 2889B → 2925B, 2890A → 2926A, 2891A → 2927A, 2892A → 2928A, 2893D → 2929D, 2894A → 2930A, 2895A → 2931A, 2896A → 2932A, 2897A → 2933A, 2898B → 2934B, 2899D → 2935D, 2900A → 2936A, 2901B → 2937B. Source comments in `src/Roda.Machines`, `src/Roda.MenuBar` and the tests use the new numbers.

**The panel, and what it is built from** (chat, 13 Dec 2026):

| Card | What | Size | Source |
|---|---|---|---|
| (chat) | **Built, slice 1** (without Edit and without folding boxes). The Machines menu becomes a panel in the form of the Programs menu: columns of collapsible boxes, search, "Groups / A to Z", one Add button, Edit, and a band of running machines on top. "The point of the menu refresh is using the horisontal menu structure like the program menu does. It is more uniquely us, and I think it is more modern." A box shows only when it has something; a collapsed box shows its count | large | Programs menu form (`docs/programs-categories-handover.md`) |
| (chat) | A fixed grammar, so that new roadmap items plug in without a new layout ("the menu mockup must be strong enough to solve everything in the roadmap, not need a refresh everything we add something"): a box is a kind of thing; a line has a dot only where the thing has on and off, a name, marks (engine, protocol, the user's tags), and a click that does the main thing; everyday actions are buttons (three at most), the rest sit behind "..."; one Add button lists the providers that can add something (2931A); search, A to Z, a tag filter and the band work across every box | large | - |
| (chat) | **Built, slice 1** (Hyper-V, QEMU, WSL, Windows Sandbox). All virtual machines are treated the same and told apart by a mark: "We agree that we treat all VMs the same, we just tag them with an icon or whatever." Hyper-V, QEMU, WSL 2, Windows Sandbox, later VirtualBox and VMware (1944D) and Proxmox machines (2580B). WSL is not a category of its own. A machine's engine decides which buttons its line has | small | - |
| (chat) | Remote machines are boxes of their own: "They are not something you administrate." Roda never probes them: a dot only where it knows (an open window, or a peer's online state) | small | 1934B |
| (chat) | **Built, slice 1.** State: a dot alone says on or off (the word beside it was redundant); a word only for saved, starting, stopping and paused. Running machines also show in the band on top with more information; "Colour blind does not equal fully blind" | small | - |
| 2924C, 2925B | **Built, slice 1:** the band with name, mark, Show and Shut down (or Stop), and 2925B. **Slice 3 added running time (QEMU, Hyper-V) and memory (QEMU: the process's working set); WSL and Windows Sandbox show neither.** The band card shows name, marks, Show and Shut down for every kind. Running time and memory are read for every kind first (QEMU already writes a start time in its run file and nothing reads it), then shown on every card together. A running machine stays in its box and also shows in the band: "I do not want the list to jump" | medium | - |
| 2932A | **Built, slice 1.** Tags, not folders: "a way to tag machines/connections that we could see which grouping they belonged to". The user's own labels, one or more per line, shown on the line, set in Edit mode; a click narrows the panel. Each existing folder (1951B) becomes a tag with the same name; the folder feature goes. Built as: `machines.json` loads old folders as tags (`MachinesStore.Load`), a tag is set from the line's "..." menu ("Tags...", commas), since Edit mode is not built | small | - |
| (chat) | **Machines side and Settings window built, slice 4 (2979B, 2980A); the Programs menu on branch `claude/programs-box-colours`.** Box colours: "we should offer a settings menu to let the user colour the different boxes according to their own wishes", from a fixed set tuned for readability in light and dark, "both" the Machines panel and the Programs menu. The heading always names the box in words, so colour is never the only sign. Mockup defaults: Outgoing connections green, Incoming connections purple, Tools neutral | medium | - |
| (chat) | Principle, 13 Dec 2026: Roda writes a client only where none exists (SPICE) or the existing one has flaws (RDP, work in progress); otherwise it runs an exe with its own interface on top. Duplication between menus is accepted: "we are not looking at both at the same time" | - | - |
| (chat) | "possibly we will build something more integrated": a richer QEMU interface may come later. Not a decision; the panel's grammar does not stand in its way | - | - |

**The boxes:**

| Card | What | Size | Source |
|---|---|---|---|
| (chat), 2928A | **Virtual machines built, slice 1; Containers built, slice 3 (the version comes from the registry, no `wsl -l -v` run).** Virtual machines, and Containers as a box of their own (3r). He said "WSL1 also goes into containers, I think" and then answered 2928A: read as WSL 1, which is not a virtual machine, sitting with the containers and WSL 2 staying a virtual machine. Roda does not read the WSL version today; `wsl -l -v` gives it | small | 3r |
| (chat) | **Built, slice 1, for RDP and SSH lines only.** Outgoing connections: the remote computers you connect to, with a mark per protocol: RDP, VNC, ICA, SSH, and databases (2121A: a click opens one in the program chosen for it; Roda stores no passwords). One box, not one per protocol (2923A). "I think outgoing, because we might run some servers ourself" | medium | 1934B, 2121A |
| 2921A | **Built, slice 2.** A "Files" button on SSH lines opens the entry in the SFTP program found on the PC; Roda moves no files itself and holds no password; a missing program gives "Get it...". The same feature as 2572A | small | 2572A |
| 2922B | A File transfer box (FTP, FTPS, SFTP, WebDAV, SMB) comes later, after Places has been checked for overlap. **Built, slice 4 (2981A):** Places was checked on 13 Dec 2026 and holds nothing for FTP, WebDAV or SMB | - | - |
| (chat) | **Built, slice 3.** Tailscale: a box of its own with the tailnet's peers as the source, shown only when Tailscale is installed and signed in (3y) | medium | 3y |
| 2926A | **Built, slice 3.** A peer that is also saved by hand is one line: the saved entry takes the peer's online dot, and the Tailscale box lists only peers not saved | small | - |
| (chat) | **Built, slice 1, read only** (Windows' Remote Desktop state and port, a running QEMU machine's SPICE port; no switch, no Stop). Incoming connections: the mirror of Outgoing; Windows' own Remote Desktop with its switch and setup (2927A plus RDP, 2934B), and what Roda itself serves, such as a machine's SPICE port on 127.0.0.1, with Stop and its reach ("this PC only"). Roda starts no server of its own for remote access in the first build (2927A) | medium | 2573A, 1812C |
| 2929D | **Built, slice 1; the Remote Desktop setup line and the multi-protocol program lines came in slice 2.** Tools: "adding a box 'Tools' and chucking everything we don't know into that". Lines with no dot that set up or manage the machinery: Roda's QEMU (opens the Spokes page: use another QEMU, update, remove), Hyper-V Manager, the Remote Desktop setup, programs that handle several protocols themselves (2933A, for example uniTerm), and a mark on the header with a line inside when something needs a fix (for example the Windows Hypervisor Platform being off). "QEMU settings..." leaves the menu | small | - |

**The ways in, and the programs behind them:**

| Card | What | Size | Source |
|---|---|---|---|
| 2930A | **Small buttons built, slice 4 (2974A, 2975A).** The primary way into a machine is the click and the first button; other ways Roda can vouch for are small buttons; ways it cannot check are not shown (it cannot know whether a guest has RDP or SSH on) | small | - |
| 2933A | **Built, slice 2** (RDP and SSH; mRemoteNG, MobaXterm and WinSCP as Tools lines; uniTerm, VNC and ICA not). One-protocol programs (`mstsc`, `ssh`, VNC and ICA viewers) get a default per protocol found on the PC, and "Open with" on a line's "..." menu; a missing one gives "Get it...". Programs that handle several protocols (uniTerm, mRemoteNG, MobaXterm, WinSCP) are lines in Tools | medium | - |
| 2935D | Citrix Workspace as a possible remote connection (ICA, in Outgoing connections): "Citrix Workspace as a possible remote connection". The owner, 13 Dec 2026: "For Citrix, both can be true", so an entry is an `.ica` file or a Workspace address. **Built on branch `claude/machines-panel-ica` (not in main):** "Add a Citrix (ICA) entry..." in the Add menu (a file with Browse, or an `https://` address); the line sits in Outgoing connections with the mark "ICA"; a click starts the file or the address through Windows (Citrix Workspace for the file, the browser for the address). Only an existing `.ica` file or an http(s) address is started; Roda keeps no password and has no "Open with" for it. Not run live | small |**Built, and in main** (audit of 21 Dec 2026, main f6c2a891; the note above that it is on a branch and not in main is out of date; not run on a screen) |
| 2936A | Connections are read only from the sources Roda reads today (Remote Desktop Connection's list, `.rdp` files in Documents, `~/.ssh/config`); others one at a time when a real file exists. Passwords are never imported | small | 1934B |

**Slice 4 (13 Dec 2026): his answers to the page `roda-machines-slice4`, kept outside the repository.** The page and his answers use the first numbers 2950-2961; they became 2970-2981 (plus 20) on merge with main, after the rail's clock took 2950-2959, so "2950B" on the page reads 2970B here. All built and checked by unit tests and a Release build; no live Roda was run.

| Card | What | Size | Source |
|---|---|---|---|
| 2970B | **Built.** Edit is a toggle in the top row (a bordered word, blue while on, with a hint line; it ends when the panel opens again). In Edit mode a click on a line opens a small editor under it, one at a time: Name, Tags (one text box, commas between), "Pin to the band" (not for saved entries), "Remove from the list...", Done. A click no longer connects. Differs from the mockup: tags are a text box, not chips; "Remove from the list..." closes the menu before it asks, so Edit mode ends | medium | - |
| 2971B | **Built.** Rename, Tags and Remove leave the "..." menu. A saved computer, database or file server keeps "Edit..." there (its own details window) | small | - |
| 2972B | **Changed 23 Dec 2026 (3r): there is no band; a pinned machine is the first in its box.** **Built.** Only machines that are not saved entries (Hyper-V, QEMU, Windows Sandbox, WSL) can be pinned. A pinned machine is always in the band: dimmed with "Start" when off or saved (a WSL distribution starts through Connect), "Show" and "Shut down" when running. Pins are kept in `machines.json` by machine id | medium | - |
| 2973A | **Decided, nothing to build:** no dragging, no ordering | - | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2974A, 2975A | **Built.** Small bordered-word buttons: "Files" on WSL and SSH lines; "Screen" (SPICE port known and a viewer found) and "Quadrum" (VNC port 5900 or more) on a running QEMU machine. Hyper-V, Windows Sandbox and RDP lines get none | small | 2930A |
| 2976A, 2977A | **Built.** "Add a database..." in the Add menu: Name, Kind (SQL Server, PostgreSQL), Server, Port (empty: the usual), Database, User (empty: Windows sign-in for SQL Server). No password, ever. The lines sit in Outgoing connections with the kind as the mark | medium | 2121A |
| 2978A | **Built.** Programs per kind work as in 2933A: SQL Server: SSMS, then DBeaver; PostgreSQL: DBeaver. "Open with" in "..." (always shown for these kinds), "Use X for every Y entry", and "Get it..." when none is found. The command lines (`-S server,port -d database -U user` for SSMS; `-con "driver=...|host=..."` for DBeaver) come from the makers' pages and were not tried against the programs. Not checked: the comma before the port in SSMS, DBeaver's driver names for PostgreSQL and SQL Server, and the folder patterns that find SSMS (written from memory; tested only against a made-up folder tree). The download-page addresses for SSMS and DBeaver were not opened | medium | 2933A |
| 2979B | **Built on the Machines side and in the Settings window in slice 4; the Programs menu connected after it** (branch `claude/programs-box-colours`, not in main until merged). The colours are stored by box name. The Programs menu has one choice for all of its category boxes (key "Programs"): `ProgramsMenu.xaml` draws each box with the colour when one is chosen and with the theme's own ground otherwise. A colour per category is not built. Not run live | small |**Built, and in main** (audit of 21 Dec 2026, main f6c2a891; the note above that it is on a branch and not in main is out of date; not run on a screen) |
| 2980A | **Changed 23 Dec 2026 (3r): no box has a colour of its own any more.** **Built.** Eight choices (Default, Green, Purple, Blue, Amber, Rose, Teal, Neutral), each with a light and a dark version; text and ground pairs checked to at least 4.5:1. Defaults: Outgoing green, Incoming purple, Tools neutral, File transfer blue. The "Box colours" group is in the Menu Bar tab of the Settings window; the heading still names the box in words | small | - |
| 2981A | **Built.** A "File transfer" box and "Add a file server..." in the Add menu, with the protocol as the mark (FTP, FTPS, SFTP, WebDAV, SMB). A click opens the file program: WinSCP or FileZilla for FTP, FTPS and SFTP, WinSCP for WebDAV, File Explorer for SMB. FTPS is opened as explicit TLS (`ftpes://`) and WebDAV as `https://`; neither was tried in WinSCP. The SSH "Files" button stays. Roda moves no files and keeps no passwords | medium | 2922B |

**Remote Desktop, in and out:**

| Card | What | Size | Source |
|---|---|---|---|
| 2927A | "A plus RDP. We need to quickly configure RDP inbound and outbound accesses from this menu": Roda starts no server of its own for remote access; a list of what Roda itself serves, with Stop; plus a switch for Windows' own Remote Desktop. Windows' other doors stay information, in the spyware checks' "Ways into this PC" (2501B, section 3w) | small | 2501B |
| 2934B | **Built, slice 2, never run against Windows.** A "Remote Desktop setup..." window, both ways, now. Inbound: on or off, which accounts may connect, who is connected, the port, which networks it listens on (for example the tailnet only). Outbound defaults: user and domain, display (full screen, size, monitors), sharing (clipboard, drives, printers), used by every entry unless the entry says otherwise. Not checked: that switching it on needs administrator rights each time, that Windows Home cannot host it, and whether a firewall rule is needed | medium | 3aa |

**The New machine window and what it does:**

| Card | What | Size | Source |
|---|---|---|---|
| 2911A | **Built, slice 2** (2911A-2915A, 2918A-2920A, 2913A, 2917A). One entry, "New machine...", always shown (also with no engine on the PC). A small window: Name, Install from (an ISO, or an existing disk), one Create button. Engine, memory, processors, disk size, network, firmware and system inside sit behind "More options" and start with values worked out from the ISO and the PC. Create makes the machine, starts it and opens its screen | medium | 1948B |
| 2912A | The window opens at once with Browse beside an empty "Install from"; Create waits for a file; the copy question (2919A, 2920A) appears under the file in the same window | small | PR 195; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2913A | Under "Install from": links that open the makers' download pages (Ubuntu, Debian, Fedora, Windows 10 or 11) in the browser. Roda downloads nothing. The list is kept in a file that can be updated without a build | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2914A | Roda chooses the engine by what is installed and shows the choice in one line ("Runs with QEMU"); "More options" holds "Run with". A Windows ISO goes to Hyper-V where it is on; any other ISO or disk to QEMU where Roda's QEMU is on the PC; with one engine, that one (2637A) | small | 2637A; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2915A | When QEMU is the engine and is missing, the window says so at once and Create becomes "Get it and create": one yes fetches Roda's QEMU through the Spokes page's download (2671A) and creates the machine | small | 2630A, 2671A; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2916 | **Built, slice 1** (the line is gone; starting an image from anywhere is not). Closed by his rule: "Roda should be capable of starting any image files, no matter which folder they are in. But it should prefer to create them within their own curated folders". "Add a machine folder..." goes | - | - |
| 2917A | "Delete..." in a QEMU machine's "..." menu, only when it is off; asks first, names the folder and its size, says it cannot be undone (no Recycle Bin: a disk can be 64 GB). An image the machine only played in place is not deleted; the list entry goes. Hyper-V machines are removed in Hyper-V Manager (a Tools line) | small | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2918A | A Windows 11 ISO gets a plain notice (it needs a TPM, which these machines do not have; its installer may stop) and the user may go on: "Rufus can remove these, so no reason to stop. That would not be MSJW". No TPM work now (2639A) | small | 2639A; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2919A | An image on an internal disk: "Ask the user when we open the file if he wants us to copy it to the roda folders or play it as-is." Playing it as is changes the file while the machine runs, and the question says so. The layer over an existing disk (2638C) is no longer the default | medium | 2638C; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2920A | An image on a network or USB disk: "Tell the user that we need to copy it to the roda folder to be able to run it." Reading: the size is shown and nothing is copied without a yes. Not checked: how Windows tells a USB hard disk from an internal one; USB hard disks may report as fixed disks | medium | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 2937B | The branch `claude/qemu-update-button` (an update button in the QEMU settings window, which is leaving) stays until the Tools box is built, then is dropped. The Tools box is built (slice 1 and 2); the branch held one commit main does not (the button text). **Done:** the remote branch was deleted on 13 Dec 2026, 12:57, on the owner's yes; commit `1a88766d` is left only in the local repository | - | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |

## 3ar. Decided: the Files menu, in blocks side by side (13 Dec 2026, questions 3000-3003)

The owner, 13 Dec 2026: "We want to do horisontal block menus for Documents, Machines and Windows Settings". "Documents" is
the folder button, Places in the code. Decision page https://claude.ai/artifact/FanVRGvFgqNaVmmZgesaZc (outside the
repo). Answered: "2910A, but music video and pictures folders are generally not used much, if at all. We need a box from
2910B, sorted by date of all the most recent user files. We would also like to see subfolders, and their size if
possible." and "2913A". 2911 (Machines) is done by another session; 2912 (Settings) was answered on 14 Dec 2026 (see "The Settings menu" below). Before that, on
the page's first options: the Recycle Bin is no use in a menu, since nothing can be dragged to it there; the bin was left
out ("Leave the bin out"), and a catch-all box ("More places") is not wanted.

**Old numbers** (13 Dec 2026): these questions were claimed as 2910-2919 on branch claude/stoic-wiles-5ddcb2 and moved
three times on merges with main, which had taken each range first (2938-2947, then 2990-2999, now 3000-3009); new = first
number + 90, letters unchanged. The decision page and the owner's answers above use the first numbers: 2910A → 3000A,
2911 → 3001 (Machines, answered by 3aq), 2912 → 3002 (Settings, answered 14 Dec 2026), 2913A → 3003A. This section was 3aq on
the branch.

| Card | What | Size | Source |
|---|---|---|---|
| 3000A (changed) | The Places menu shows your files in boxes side by side: a Recent box with the newest files from all your folders, by date; then Downloads, Documents and Desktop, each with its subfolders (and their size) and its newest files. A line on top finds any file; This PC beside it. No Music, Pictures or Videos boxes, no Home, Program Files or Recycle Bin, no catch-all box | medium | - |
| 3003A | The folder button is called Files (Norwegian "Filer") | small | - |
| (with 3000) | Boxes in a menu fill two columns at least, evenly, the last box in each column stretched so the columns end on one line; more columns when the screen's height needs them. Up and Down run through the lines in order, Left and Right jump between columns. The same rule as the Roda menu's answer of 13 Dec 2026 (its own branch; on main 2900-2909 are other cards), for every menu in boxes that asks for it | small | `MenuBoxes` |
| (after the VM test) | The owner, 13 Dec 2026, "Yes, all menus": in every Roda menu, the line chosen with the keys is lit as the line under the mouse is. Before, only the mouse lit a line, so the keys moved without showing where | small | `Themes/Default.xaml` |

**The Settings menu (14 Dec 2026, cards 3002, 3080-3086).** 3002 was asked on the first page as 2912 and never answered, so the card got lost between sessions. The owner's wording on 13 Dec: "We want to do horisontal block menus for Documents, Machines and Windows Settings". A second decision page (outside the repo, `settings-blocks`) asked what was still open; he answered on 14 Dec 2026: "3002A 3080A 3081A 3082B 3083B 3084A 3085B 3086A", every answer the page's recommendation. **Built on 14 Dec 2026** in `SettingsMenu.cs`, with the panel changes in `MenuBoxes.cs` (a folded box, the heading's count, icon and arrow, a box tint) and the heading template in `Themes/Default.xaml`; unit tests in `WindowsSettingsMenuTests.cs` and `MenuBoxesTests.cs`; not run live (see section "Decided, not built"). Settled before, and kept: Windows' own categories and order (2041C), the third level (2042B), pages the PC lacks hidden (2044A), Control Panel and tools A to Z (2045A, 2046A), the search line on top (2043C), pins (2047A), greyed with the reason while Roda is the shell (2049A), category icons (2051A), RodaPE unchanged (2050), the Files menu's rules for columns and keys (above), box colours settable (2979B, 2980A).

| Card | What | Size | Source |
|---|---|---|---|
| 3002A | One box per category, in Windows' order, with its pages as the lines inside (eleven boxes, filled down the columns). Home, which is only a link, becomes a small button at the right of the search line | large | `SettingsMenu.cs`, `MenuBoxes`; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3080A | A first line "Overview" inside Network & internet, Personalisation, Privacy & security and Windows Update, the four categories that have a page of their own. A heading only names the box and folds it | small | 3002A; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3081A | Sub-pages (Display, Night light ...; Privacy's "App permissions") stay a fly-out beside the line, the page itself first (2042B kept) | small | 2042B; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3082B | Control Panel and Windows tools are one small box, "Classic", with two lines that open fly-outs of their applets A to Z ("All Control Panel items" first), the last box of the last column | small | 2045A, 2046A; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3083B | Pins sit in a band of small buttons under the search line, shown only when something is pinned; drag to order works left and right; a pinned page stays in its own box too | small | 2047A; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3084A | Typing in the search line replaces the boxes with one "Results" box in the first column: name, with its place (System > Display), best first, the first lit; Enter opens it | small | 2043C; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3085B | Boxes fold to heading and count with a click on the heading, as in the Machines panel; all start open; the folds are remembered | small | 3aq; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3086A | The Box colours group in the Settings window gets one row, "Settings menu", for all the menu's boxes, as the Programs menu has; Default is the theme's own ground | small | 2979B, 2980A; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |

**Edit mode (19 Dec 2026, asked for in chat after the menu showed in two columns).** An Edit button on the search line, as the Files menu's: the number of columns (Auto, 1 to 4; one column scrolls as a whole), and on each row and box a toggle for who sees it, User, Expert or None. "Expert view" beside it shows the Expert rows too. None is also left out of this menu's search line; pins always show.

Rules applied without a question (drawn on the page): while Roda is the shell, a note line across the top and every Windows Settings line greyed with the reason (2049A); the category icons in front of each heading (2051A); a small screen gets more columns, as the Files menu does (not seen on a small screen yet).

## 3as. Decided: Roda settings, the setup and the Roda menu, cleared up (13 Dec 2026, cards 3010-3013, 3020-3024)

The owner, 13 Dec 2026, on the setup and the Roda menu: "I think it is very convoluted and stuff appears several times.
The install menu has options I think should not be there, because it is just confusing. it is not MSJW." Then, on
Roda settings: "You need to go through all the tabs. This is where insanity lives". Two decision pages outside the
repo: https://claude.ai/artifact/PjBQzx7gSao9m5aGStv2pw (the setup and the Roda menu, which shows the old numbers
2900-2904; new = old + 120) and https://claude.ai/artifact/Y6xE5jgvurJ1CHif2QwV8K (Roda settings).

Answers: "2900A · 2901A · 2902B · 2903A · 2904A" (now 3020A 3021A 3022B 3023A 3024A), then "Give me back the Tools and
This PC boxes, but put them in horisontally, like the program menu instead of vertically"; and "3010A · 3011A · 3012A ·
3013A".

| Card | What |
|---|---|
| 3020A | The setup asks only for Roda's folder, and only when it is not set; no Welcome, Licence, Components or Finish pages. A first install starts Roda at sign-in beside Windows; Roda always starts when the setup ends. "Make Roda my logon shell" leaves the setup. An update run shows no pages; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3021A | The Start-menu folder: Roda, Go back to Explorer, Uninstall Roda. "Make Roda my shell" goes (and is removed on update); Roda's Programs menu hides "Go back to Explorer"; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3022B (changed) | The Roda menu: the Roda card across the top (mark, version, how long on this PC, how it runs), then boxes in two columns, filled evenly with the last box of each column stretched: Roda (Roda settings, What is where..., Exit Roda...), Tools (Find files..., Run..., Task Manager), This PC (Lock, Sleep, Hibernate when the PC can, Sign out..., Restart..., Shut down...). Check for updates, Spokes..., Windows Settings and Control Panel leave the menu. RodaPE keeps its own menu; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3023A (widened) | Power is in the lower-right corner as well: the status panel's power strip gets Lock, and Hibernate when the PC can; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3024A | Roda looks for a newer Roda and its parts once a day (changes 411 in one point; nothing downloads without a yes). A mark on the Roda button and "Roda x is ready" as the Roda menu's first line, opening Roda and its parts; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3010A | Every part keeps its own settings, on its right-click, in a card beside it: the clock, the info stamp, the desktop and wallpaper, the menu bar, the window bar, rooms, the screen grabber, the notification area, clipboard history, the Roda menu's own entries. Roda settings keeps five pages down the left side: Look, Keys, Starting Roda, Roda and its parts, AI. "Find setting..." searches both |
| 3011A | Roda and its parts: one page, Roda as the first row, then every part with one button each (Update, Add or none); one "Update all" (parts first, Roda last); one "Roda looked at ..." line |
| 3012A | Starting Roda: "When you sign in" as three cards (Windows only, Roda beside Windows, Roda as your desktop), with the way back said under them, and Roda's folder below. Replaces "Start Roda when logging in", General's shell switch and Advanced's "Set Roda as Shell" |
| 3013A | Logging level, software rendering, time and date format strings, the auto-hide delay and the file manager path go; Roda decides each. The developer channel stays as one tick at the foot of Roda and its parts |
| Handled in code | "Automatically check for updates", "Default programs category", "Programs menu layout" and "Date format" removed (they do nothing); no "Restart Roda to apply" box (changes apply at once; language and drawing restart Roda when the window closes, after saying so once); one notification-area switch with no restart; "Search in the centre" can be Space; a taken key offers the nearest free one; lines that cannot apply are hidden, not greyed; RodaPE shows no status panel settings; "window bar" everywhere; Roda watches the AI profiles folder; Hibernate shows when the PC can (the ShowHibernate tick goes); "Sign out" and "Shut down" everywhere; Exit Roda gets a "Restart Roda" button in place of Shift |

## 3at. Decided: a Wi-Fi scanner (13 Dec 2026, cards 3032-3037)

The owner, 13 Dec 2026: "Roda - wifi - I want to look at how to integrate this code. We do not have a wifiscanner, it
would be useful", about https://github.com/PichlerMartin/wifi-analyzer-visual-studio. That repository has no licence
(checked 13 Dec 2026), so it gives ideas only: no code from it is used. Roda's network item already calls `WlanScan`
and `WlanGetNetworkBssList` (`NetworkService.cs`) but reads only the name and frequency of each access point. Decision
page "Roda: a Wi-Fi scanner", outside the repository. Answered: "3032A 3033B 3034A 3035A 3036A 3037B". Then in chat,
13 Dec 2026, on which 5 and 6 GHz channels may be suggested: "B, follow the region" (3038B). Then, after trying the
window (13 Dec 2026, "How can you tell which is which net?"), in chat: "a" (3039A). Follow-ups 3040-3049, in chat:
"Yes, that is what I wanted" (3040A). Then, after trying the window again ("still very confusing": two units of one
network looked like one), in chat: "a" (3041A). On 3040A, as IEEE's terms forbid shipping a copy, in chat: "3040A"
(A: the user's own PC fetches the list at a button; B was to drop it). On "a lot of air under the network names"
(empty space under the list's rows), in chat: "a" (3042A).

| Card | What |
|---|---|
| 3032A | A "Nearby networks..." line at the foot of the network item's Wi-Fi list (menu bar or status panel, as 1761 places it) opens the scanner in a window of its own; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3033B | The window lists every access point (network, access point address, signal in dBm, band, channel, Wi-Fi kind, security), sortable by any column, and under it a graph per band of how crowded each channel is; clicking a row marks its access point in the graph; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3034A | A line names the least crowded channel for each band the adapter can hear, beside the channels the connected network uses. Roda only advises; it does not change the router; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3035A | In both builds: the desktop Roda and RodaPE in Ianitor; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3036A | Built on Roda's own Wi-Fi code: the extra fields are read from the access-point entries `NetworkService` already fetches. No ManagedNativeWifi, one Wi-Fi layer |
| 3037B | "Copy" puts the list on the clipboard as text; "Save..." writes the list and the suggested channels to a .md file where the user chooses (in RodaPE, the stick by default); **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3038B | "B, follow the region": the 5 and 6 GHz suggestions follow Windows' region. EU/EEA and US get their own channel rules; every other region, and one that cannot be read, gets the channels allowed almost everywhere (5 GHz 36-48, 6 GHz 1-93). Radar (DFS) channels may be suggested but are marked; on a tie a channel without radar wins; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3039A | "a": Every network name gets its own colour. All its access points are drawn in that colour, and the name is written on top of each shape. The rows in the list get a colour dot to match. Clicking a row still makes its shape stand out. Hidden networks share one muted colour, labelled "(hidden network)". Where two networks share a channel the names are stacked rather than drawn over each other; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3040A | "Yes, that is what I wanted": the maker of each access point is shown next to its address, from IEEE's public MA-L register, with no address looked up online. IEEE's site terms (read 13 Dec 2026) say its data is copyrighted and may not be used without written consent, so Roda ships no copy; then "3040A": the user's own PC fetches IEEE's list at a button in the window, and only the file is asked for; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3041A | "a": Every shape gets its own label: the network name and the end of its address, in the form "network name · xx-xx" (his examples named his own network and are left out here), stacked where they meet. The "2" and "1" counts over the channels go, since the labels already show what's there. This replaces 3039A's one name per network and channel; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3042A | "a": the window opens fitted to what it hears on the first scan: the list just tall enough for its rows, up to about 12, and it scrolls past that. It sizes itself once, when it opens, so it does not jump at each rescan; dragging the window bigger still gives the room to the list; **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| Handled in code (rule: never ship broken) | The suggestion line said "least crowded: channel 1 (no access points)" while the graph showed 2 there (his own network's). It now reads, for example, "2.4 GHz: channel 1 is the least crowded: no other networks there, and your network already uses it.", counting other networks' access points, with the radar mark kept. On 2.4 GHz the axis now has room past channel 1 and the last channel, so a shape there is drawn whole; on 5 and 6 GHz the shapes already fitted |
| (Roda decides, 3013A) | The window rescans by itself every few seconds while open and stops when it closes; a Rescan button too |
| (rule: never ship broken) | Since Windows 11 24H2 a program gets "access denied" from the Wi-Fi list calls unless location is on and desktop apps may use it (Microsoft, "Changes to API behavior for Wi-Fi access and location"). The scanner and the network item say so and offer "Open location settings". Not checked: whether Windows PE asks for this consent |

**Built** (13 Dec 2026, branch `claude/wifi-scanner`, not in main): `WifiScannerWindow.xaml` and its code in
`src/Roda.MenuBarExtensions`; the access points are read in `NetworkService` (`ReadBssList`, which the bands of 1200B
now use too) and the rules are in `NetworkLogic`, with tests in `Roda.Network.Tests`.

- The button "Nearby networks..." sits beside Rescan in the network item's bottom row, shown while Wi-Fi is on.
- Each access point's security is read from its own beacon (the RSN element's key management, else a WPA element, else
  the privacy bit for WEP), so a hidden network and a name heard with two kinds of security each get their own.
- The suggestion: on 2.4 GHz channels 1, 6 and 11 are compared, and every access point whose centre is less than
  25 MHz away counts against a channel. On 5 and 6 GHz the width each access point uses is not read, so 80 MHz blocks
  are compared (36-48, 52-64, 100-112, 116-128, 132-144, 149-161 on 5 GHz; all fourteen blocks from 1-13 to 209-221
  on 6 GHz), as far as the region allows them (3038B, below). The fewest wins; a tie goes to a block without radar,
  then to the block whose loudest neighbour is weakest, then to the lower channel. The connected network's own access
  points (the same name) are not counted.
- The window asks for a scan every 5 seconds while it is open, reads the list when Windows says a scan is done, and
  stops when it closes.
- 3038B, the region: Windows' own region setting (`GetUserGeoID`, the country in Time & language, not the format
  language) is read as a two-letter code. The rules come from the Linux wireless-regdb, `db.txt` at commit
  `412d41068c46` (24 Nov 2026; ISC licence, noted in `THIRD-PARTY-NOTICES.md`). A block is allowed when all four of
  its 20 MHz channels lie inside the allowed ranges:
  - EU/EEA (the 27 EU countries, Norway, Iceland, Liechtenstein, and Switzerland, whose rules in regdb are the same
    as Germany's): 5 GHz 36-48, and 52-64, 100-112, 116-128 with radar; 6 GHz blocks 1-13 to 81-93 (5945-6425 MHz).
    Block 132-144 is left out because 144 is not allowed there (132-140 alone is, but not as an 80 MHz block);
    149-161 is left out because regdb allows 5725-5875 MHz there only at 25 mW, for short-range devices.
  - US: 5 GHz 36-48, 52-64, 100-112, 116-128 and 132-144 with radar, 149-161; 6 GHz all fourteen blocks
    (5925-7125 MHz).
  - Every other region (the United Kingdom too: its rules in regdb differ from the EU's), and a region that cannot be
    read: 5 GHz 36-48, 6 GHz 1-13 to 81-93.
  - A radar block in a suggestion gets "radar check: the router may move". The window and the saved file say which
    rules were used.
- 3039A, a colour per network: eight colours, each in two shades of the same hue (light on the dark themes, deep on
  the light ones, chosen by the brightness of the dialog's background); every shade is at least 4.7:1 against the
  dialog and list backgrounds of the themes it is used on, so the names drawn in it read as text. A name gets the
  next colour when it is first heard (names first heard in the same reading in name order) and keeps it while the
  window is open; with more than eight names the colours repeat and the names on the shapes tell them apart. Hidden
  networks are grey. Shapes are filled with their colour faintly and outlined in it; the clicked row's shapes get a
  stronger fill and a thicker outline. The dot is at the start of the Network column. (Built first with one name per
  network and channel; 3041A replaced that, below.)
- 3041A, a label per access point: every shape has its own label in its colour, the network's name and the last two
  bytes of its address as the list writes them ("(hidden network) · xx-xx" for a hidden one), just above the shape.
  Labels that would overlap move up above each other and the graph grows to hold them; each label has the window's
  background faintly behind it, so the outlines it crosses do not cut through the text. The counts over the
  channels are gone.
- 3040A, maker names: a Maker column after Access point, and a "Get maker names" button (then "Update maker
  names") beside Rescan. It fetches `https://standards-oui.ieee.org/oui/oui.csv` (about 4 MB) and keeps it as
  `oui.csv` in Roda's data folder; in RodaPE in `\ianitorpe\roda` on the stick, which survives a restart. The file is
  read when the window opens. A maker is looked up by the first three bytes of the address; an address with the
  "locally administered" bit set (made up by the device, as phone hotspots do) reads "(private address)", and one not
  in the list is left blank. Copy and Save get a Maker column once the list is there. Without a network, RodaPE says
  to copy `oui.csv` from a PC's Roda folder onto the stick.
- 3042A, the window's height: at each reading in its first 15 seconds the window takes the height that shows the
  list's rows, up to 12, centred where it was and kept inside its screen's work area (never below its smallest
  height). After that it does not resize itself while open. Built first to fit at the first reading only, but that
  reading is Windows' cached list: in the test program (13 Dec 2026) the fresh scan added a seventh access point
  seconds later, which slid behind a scrollbar.
- The network item: with "access denied" the Wi-Fi section says why and offers "Open location settings"
  (`ms-settings:privacy-location`; not in RodaPE). When the connection's details are withheld, the item still shows
  Wi-Fi as connected, with "name hidden by Windows" and no signal.

## 3au. Decided: the clock's own window (14 Dec 2026, card 3100)

The owner, in chat: a left click on the time offers two choices, "the roda clock menu or the windows date and time
settings"; the clock menu is a window with "a mockup of what is shown when unfolded" on one side and "an easy to use
picker to change the options" beside it, "OS X pretty, not linux crontab". Agreed on sketches the same day.

| Card | What | State |
|---|---|---|
| 3100 | Left: the time on the bar and the panel's clock block, with Face and time / Face only / Time only under it. Right: Seconds, Weekday, Date, Year and Week number, each Off / Block / Both, and Time format (13:23 / 1:23 PM). Under them: Convert dates, Synchronise time, All clock settings. These ticks and the "Big clock" box leave the Settings page (RodaPE keeps the ticks). Day and month names are in Roda's language, not Windows'; the four copy lines still follow Windows. A bar format typed before 13 Dec is read by its letters, so the switches show what the bar shows. A click on the time at the screen's corner no longer opens the panel | **Built** 14 Dec 2026 and tried in the Roda-Test VM the same day |

## 3av. Decided: CPU and RAM on the menu bar (16 Dec 2026, cards 3180-3185, all answered)

**Replaced 23 Dec 2026 (4210, section 3bc):** the item is removed; the Tasks button shows the load. 3184B (one shared reader) stands. 3183B (red when Vigil says usage stayed high) is still not built and would now belong to the Tasks button.

The owner, 16 Dec 2026: "The small cpu and ram usage form would be nice to have, probably on the top menu bar." Page `topbar-meter` (outside the repo). Answers 3180A 3181A 3182A 3183B 3184B 3185A, every one the recommendation.

| Card | What | State |
|---|---|---|
| 3180A | Two thin vertical bars, CPU then RAM, about 5 px wide each, among the right side's hardware icons | **Built** (16 Dec 2026): `src/Roda.MenuBarExtensions/MeterMenu.cs` |
| 3181A | A movable item, off by default; ticked on in the menu bar items list. It starts in the menu bar; right-click gives "Move to the status panel" and a drag also moves it, like the mouse item (the owner, 16 Dec 2026: "Add it to PR 306"). Desktop build only | **Built**: `MenuBarItemOrder.Meter` (after Mouse), `BarObject.Meter` (default place the menu bar, `Placements.DefaultPlace`), `Settings.EnableMenuExtraMeter`. In the rail the hover list opens to the left; not seen on screen |
| 3182A | Hover: a small list with the exact numbers and the busiest programs by CPU and by memory (programs with several processes count together). Click: Task Manager | **Built**: `BusiestPrograms.cs`. The list does not yet use the one flyout template of cards 3150-3159 (claimed on another branch, not checked whether built) |
| 3183B | The bars turn red only when Vigil says usage stayed high, with Vigil's plain-words warning (2506A: Vigil owns the limits). Until Vigil has that check the bars keep one colour | **Not built**: Vigil has no usage check (file names only searched, 16 Dec 2026) |
| 3184B | One shared reader for CPU and memory, every second while the info stamp or the item is showing; the stamp keeps its own display pace (it now shows the mean of the last 5 seconds) | **Built**: `src/Roda.InfoStamp/SystemLoad.cs`; the stamp's own copy of the two Windows calls is gone |
| 3185A | CPU and RAM only; disk, network and graphics as their own card when wanted | - |

Checked in Windows only by tests and a Debug build of the whole app; not yet seen on screen (16 Dec 2026). From PcMeters (MIT, mtranchi/PcMeters) only the idea of the hover list and the red warning was taken, no code.

## 3aw. Decided, not built: Argus as a Spoke, and the task manager candidates (16 Dec 2026, cards 3170-3179, all answered)

The owner, 16 Dec 2026: "I think B" (a Spoke, its own program), then "put both on the backburner, just log them in as task manager candidates. We have other priorities." Page `argus-spoke` (outside the repo). Answers 3170A 3171B 3172B 3173B 3174A 3175A 3176A 3177A 3178A 3179B, every one the recommendation.

| Card | What | State |
|---|---|---|
| 3170A | Cut Argus's temperatures, power and SMART: Spoke-Sincere reads them (built, v0.1.0.1, 11 Dec 2026) | Not built (backburner) |
| 3171B | Keep Argus's Startup page until Vigil's Startup doctor works | Not built. **Vigil now reads everything the PowerShell Startup doctor reads (Spoke-Vigil PRs 3-5, 16 Dec 2026), read only; Roda does not call it yet and Turn off stays in Ianitor (2514A), so Argus's Startup page stays until Roda shows the list** |
| 3172B, 3173B | Keep file locks; hide pages, do not delete code | Not built (backburner) |
| 3174A | Roda catches Ctrl+Shift+Esc itself and starts the task manager; no registry hook on `taskmgr.exe`; the Ctrl+Alt+Del button stays Windows' on stock Windows (a LiberNT logon screen could own it later, not checked) | Not built (backburner) |
| 3175A, 3176A, 3177A | Cut Argus's updater and its tray, desktop and taskbar monitors; keep its AI access, off by default | Not built (backburner) |
| 3178A, 3179B | The Spoke is called Spoke-Argus; a LiberNT run comes later | Not built (backburner) |

**Task manager candidates (backburner, none started):** Argus (Ray-lea/Argus, Rust, AGPL-3.0); CyberManager (CyberGems/CyberManager, C# WPF .NET 10, GPL-3.0-only); Awam (mrsealhh/awam, C#, MIT, created 15 Dec 2026, a C# replica of Argus's pages on AwAUI; `Awam.Core` has no AwAUI package reference, its pages do; the owner: converting AwAUI to WPF "is rather trivial compared to porting everything from rust"). AGPL and GPL code is ideas only in Roda; MIT code can be ported with its notice. Nothing was run or compared.

## 3ax. Decided: the change board (16 Dec 2026, cards 3190-3197, all answered)

The owner, 16 Dec 2026: a local change-management board, open source, C#, "we want csv or jason anyway"; GitHub is "secondary" (roadmaps and gaps); "focus on the local first". Page `change-board` (outside the repo). Answers 3190B 3191B 3192A 3193A 3194A 3195B 3196A 3197B, every one the recommendation.

| Card | What | State |
|---|---|---|
| 3190B | Columns Idea, Decided, Building, Built, Released; a Decided card shows in the theme's accent colour (`RodaBarAmber`: amber in most themes, steel blue in Metal Light and Metal Dark) | **Built**: `BoardColumns` (`src/Roda.Board/Board.cs`), `BoardWindow.xaml.cs` |
| 3191B | A card holds number, title, column, owner, risk, approver, linked PR or commit, effort, notes and a history written on every move | **Built**: `Card` |
| 3192A | One `board.json` per project | **Built**: `BoardStore` |
| 3193A | The file lives in the project's repo | Nothing to build; no `board.json` is in Roda's or Ianitor's repo yet. Roda is public, so card text carries no drive paths |
| 3194A | A window in Roda, opened from the Roda menu ("Change board...") | **Built**: `OpenChangeBoardCommand`, `BoardWindow` |
| 3195B | A list of boards; "Add board..." points Roda at any project's `board.json` | **Built**: `Settings.BoardFiles` |
| 3196A | CSV export and import of the flat columns; history stays in the JSON | **Built**: `BoardCsv` (reuses `Roda.Clipboard.CsvCodec`) |
| 3197B | A card cannot move to Released without an approver and a linked PR or commit; the CSV import follows the same rule | **Built**: `BoardOps.Move`, tested |

Checked by unit tests (`Roda.Board.Tests`, 6) and a Release build. Run live on 16 Dec 2026 (Roda 0.4.1182, Metal Light): the menu entry, Add board, Add card, Move with the Released rule, CSV export and import; that run found and fixed a Move that never moved a card (PR 320). Dragging a card to another column (a shortcut for Move, same rule) was added after that run and tried live the same day in a second run on a scratch board: a drop on another column moves the card and writes history, a drop on Released without approver and link is refused and the card stays, with both it moves, a drop on the same column changes nothing. Not tried: a column that scrolls, a second screen, touch.

## 3ay. Decided: the Startup list window (16 Dec 2026, cards 3220-3226, all answered, not built)

The owner, 16 Dec 2026, after the Startup doctor's reading was merged into Spoke-Vigil: "Start with a design page". Page `startup-window` (outside the repo). The page numbered the cards 3190-3196 by mistake, because the change board (3ax) already holds 3190-3197; they are 3220-3226 here, in the same order. Answers 3220A 3221A 3222B 3223B 3224B 3225B 3226A, every one the recommendation. Spoke-Vigil is the reader (2514A); Roda does the showing and the Turn off.

| Card | What | State |
|---|---|---|
| 3220A | Its own window, opened from the Roda menu ("Startup programs...") and from an "Open the list" button on the alerts | **Built** (16 Dec 2026): `StartupWindow`, `OpenStartupListCommand`; "Startup programs..." under Tools in the Roda menu; the alert's "Open the list" button |
| 3221A | Opens on what to look at, worst first, with filter buttons by kind (programs, services and drivers, scheduled tasks, browsers, proxy and hosts); "Looks fine" is hidden until a box is ticked, and the count says how many are hidden | **Built**: `StartupList.Read` (Vigil's startup check, every entry), filters by kind, "Looks fine" behind a tick with its count |
| 3222B | Turn off for every kind, each with Undo: scheduled tasks switched off (not deleted), services and drivers set to Disabled, browser add-ons moved to quarantine, proxy settings; a boot driver asks first and says plainly that it is risky | **Not built** (1457A: risky repairs get a warning, not a missing button). **Part built** (16 Dec 2026): Spoke-Vigil PR 6 gives each live entry a key; `StartupTurnOff` turns off and undoes Run-key values, startup-folder files, services (Disabled; a boot driver asks first) and scheduled tasks, with a log that survives a restart; Undo is under "Turned off" in the window. Tested for files and Run values; services and tasks are not tested (they need administrator rights; when one fails for that, the window offers to do it as administrator, 3226A). **Built** (16 Dec 2026, Spoke-Vigil PR 8): browser add-ons and the Windows proxy. A Chrome, Edge or Firefox add-on (its folder or file) is moved to the quarantine folder and Undo moves it back; a locked one says "Close the browser first."; the proxy server is switched off (`ProxyEnable` 0) and a proxy script (`AutoConfigURL`) is removed, the old value kept for Undo. Tested with throw-away folders and a throw-away registry key. **Limits:** an add-on forced by a browser policy comes back; Chrome and Edge may show a "repair" notice; nothing was tried with a real browser; programs already running keep the old proxy until they re-read it; search engine, start page and hosts entries have no Turn off |
| 3223B | "Check this PC" shows one line for the whole startup check with an "Open the list" button; a suspicious startup item still gets its own red item | **Built**: `VigilRunnerBridge.ToAlerts`, tested |
| 3224B | "Keep" is tied to the name, where it starts, and the file (path, date and size); a changed file comes back as new, "changed since you kept it" | **Built**: `StartupKeepStore` (the id plus the file's path, size and date), tested |
| 3225B | The watcher keeps its two places (Run keys, startup folders) but Vigil judges each new entry: the alert carries the mark and the reasons, and a "Looks fine" entry is a quiet notice. Scheduled tasks and services in the watcher are a later step | **Built** (16 Dec 2026): `StartupList.Judge` and `Match` (Vigil's key per entry), `AlertSources.StartupAlert`: red and urgent for Suspicious, yellow for Look at this, a green notice that goes away after 2 minutes for Looks fine; Spoke-Vigil PR 7 makes newness cost no point, since every entry the watcher sees is new. If Vigil cannot judge, the alert is the plain one. Tested: the match and the alert colours. **Not checked:** a real new entry on a running Roda. The watcher still covers only Run keys and startup folders |
| 3226A | What cannot be read without administrator rights is shown plainly, with one button that asks Windows for the administrator prompt and reads the rest, for that window only | **Built** (16 Dec 2026): "Read the rest as administrator" appears when Vigil says some of the list could not be read; it starts `Roda.exe /startup-admin <job file>` with Windows' administrator prompt (`StartupAdminLauncher`, `StartupAdmin.Execute`), which reads the list or does one Turn off or Undo, writes its answer to a file and ends; Roda itself never runs elevated. Checked: the helper mode ran on a throw-away file without elevation, and a test covers `Execute`. **Not checked:** the administrator prompt itself and a real elevated read. **Changed** (25 Dec 2026, 4314A and 4315A, the owner's answers on the decision page): that step runs from the protected copy of Roda in Program Files (section 3bb), takes only the action and which entry is meant, and answers over a pipe instead of a file. What it turns off is written down, and its files are kept, in `%ProgramFiles%\Roda\StartupTurnedOff`, which only administrators can write; Undo as administrator reads only from there. An entry turned off as administrator before that is not in that list: Undo then says where it stood, and it is put back by hand. As administrator Roda moves files only out of the startup folder for everyone on the PC. A scheduled task that only administrators can see now asks for the rights; before, Roda said that it does not exist. **Tried in a virtual machine** with administrator rights (25 Dec 2026): the read, Turn off and Undo of a value, a service, a hidden task and a shortcut in everyone's startup folder. Such a shortcut asks for the rights from the start since that trial, also in the default folder when the folder was moved. The new-startup-item alert opens this list when Turn off needs the rights, and a Roda that itself runs as administrator turns off what is for everyone through the same step. **Not checked:** those last changes in the virtual machine, and the download of the protected copy, which needs a real release |
| 3280D | Hover on the rail's icons: each theme decides (raised, flat tile, or an accent mark); a theme that sets nothing gets the depth rule as written (raised, lit from above). The owner, 16 Dec 2026: "what is raised or not can differ from theme to theme" | **Built** (16 Dec 2026): `IconFrame` (Roda.Common) reads `RodaIconHover` / `RodaIconHoverLine` and falls back to `MenuHeaderButtonRaised` / `MenuHeaderButtonHoverBorder`, so no theme file changed. Option C (accent glyph and a bar under it) is built (16 Dec 2026, a theme sets `RodaIconHoverMark`); Dark, Glass, Light, Metal Dark and Metal Light choose it (17 Dec 2026), the Wood themes do not |
| 3281C | Rest: flat, but a theme or icon set may give every rail icon one plate through one key | **Built**: `RodaIconPlate` / `RodaIconPlateLine`, empty in every theme on main; Wood Dark's brass plates are the wood thread's to set |
| 3282A | The "on" state (pin pinned, timer running, do not disturb, presenting): accent glyph on the active plate | **Built**: `IconFrame.SetSelected`, keys `RodaIconOn` / `RodaIconOnLine`, falling back to `RodaBarActive` / `RodaBarLine` |
| 3283A | Disabled: dimmed to 45%, no hover, press or focus | **Built**: `IconFrame.DisabledOpacity`; volume with no sound device is now disabled, not just dimmed |
| 3284A | Volume, battery and the program icons get the standard like every other icon | **Built**: each hands its frame to `IconFrame.Attach`; the volume pop-up and the clipboard window show the open frame while shown. Not built: keyboard focus for these three (they cannot take focus yet) |
| 3285A | The menu-bar twins use the same standard as the rail | **Built**: `BarButtonItem` (light/dark, timers, Dnd, presenting) now goes through `FlatMenuButton`; the clipboard, CPU/RAM and keyboard-device buttons get `StripButton` through `BarObjectUi.UseStripStyle` where the menu bar had no style for it. Not run on a real desktop (16 Dec) |

Part of the build, not a card: Roda carries Spoke-Vigil at a commit from before the startup check, so the build moves it up. Argus's Startup page stays until this window works (3171B).

## 3az. Decided: the CSV/SQL client, Spoke-Quaero (16-17 Dec 2026, cards 3320-3329 and 3350-3356, all answered)

The owner, 16 Dec 2026: "open new session for the csv/sql client", from "Do these first", items 1-4 in
`docs/INSPIRATION-VALUE.md` (DuckDB; Microsoft.Data.SqlClient and ODBC; the Snowflake connector and the ADBC Databricks
driver; ClosedXML). Page "Roda: the CSV/SQL client, first slice" (outside the repo). Answers 3320C 3321A 3322A ("B on the
roadmap") 3323A 3324A 3325A 3326B 3327C 3328A 3329A, every one the recommendation. The cards were first meant as
3290-3299; the Indago duplicates page took those the same evening.

Settled before the page, not asked: CSV stays the main local file and DuckDB queries it in place (9 Dec 2026); DuckLake
is the opt-in workspace (decision A, 9 Dec 2026) and comes after the first slices; the sheet is ReoGrid + Grist;
connection secrets are Spoke-Ego's (3z, "No part of Roda signs in on its own or keeps its own secrets"), and until Ego
exists they sit in Windows' credential storage, per user, never in a settings file, as for Garrio (3111B). This answers
the first of the two questions left in INSPIRATION-VALUE.md; 3320C answers the second.

| Card | What | State |
|---|---|---|
| 3320C | A Spoke of its own: its own repository and a program that also runs without Roda (on a PC where Roda is not the desktop). Roda builds it in as a submodule and opens it, as with Fanum and Indago; the Spoke Manager can leave it out. Not Spoke-Quadrum (machines) and not inside Roda | **Part built** (16 Dec 2026): the public repository Erlbon/Spoke-Quaero (made on the owner's yes). Built as Spoke-Quadrum is, not as a submodule: a part of kind "spoke" in `spokes.json`, fetched on the Spokes page from the Spoke's own release (`Spoke-Quaero-<version>-win-x64.zip`, self-contained, 86 MB, made by its `pack.ps1`), so Roda's setup does not carry DuckDB (59 MB alone); the card's own words had both "submodule" and "can be left out", and only this route gives the second. Released as Spoke-Quaero v0.1.0 (16 Dec 2026, on the owner's yes): the zip and SHA256SUMS, checked by downloading it back. A running Roda offers the part once a Roda release carries the new `spokes.json`; not tried through the Spokes page |
| 3321A | Its name: **Spoke-Quaero**, Latin "I ask, I seek", the root of "query". A name check before its first release (2540B); the French-German search project Quaero (ended) is the known namesake, not checked | **Built** (code found 21 Dec 2026, main f6c2a891; not run on a screen) |
| 3322A | A window, opened from the Roda menu's Tools box and listed under programs like any other. A Data room (3322B) is wanted later, on this roadmap: a room (2530A) for data on a whole screen, a virtual desktop or in a window, with a room bar | **Part built** (16 Dec 2026): "CSV/SQL..." in the Tools box (`OpenQuaeroCommand`), greyed with "Spoke-Quaero is not installed" and "Get Spoke-Quaero..." until the part is there. Not run in a live Roda. Not built: a line under programs; the Data room is Later |
| 3323A | An opened CSV gets a short table name from its file name (spaces, dots and other signs become `_`), shown in the list on the left; a quoted path in the SQL works too. The CSV is never changed | **Built** in Spoke-Quaero (16 Dec 2026): `QueryEngine.Open`, `TableName`; a second file of the same name gets `_2`. Files in the Windows code page are read as Latin-1, files the strict reader refuses in DuckDB's lenient mode. Tested |
| 3324A | Three parts: opened files (later databases and their tables) in a list on the left, SQL in the middle, the grid below, a status line with row count, time and Export | **Built** (as 3323A): `MainWindow`, Metal Light's colours, not its cut corners or Jost. Run on the build PC through UI Automation, not looked at by eye |
| 3325A | The grid fetches rows as you scroll: the status line gives the full count, every row can be reached, only rows near the screen are held. Export always writes all rows | **Built** (as 3323A): `RowPages`, pages of 500 rows, 8 held. A 2-million-row CSV (68 MB) counted in 0.2 s, about 300 MB in all, the last row reached by scrolling. The grid's own sorting is off |
| 3326B | Export to CSV and to .xlsx (ClosedXML) in the first slice; reading .xlsx in comes in the next slice | **Built** (as 3323A): `ExportCsv` (DuckDB's COPY), `ExportXlsx`; a result over Excel's 1,048,575 rows is refused with the reason. Tested, and run through the window's Save dialog. Not built: .xlsx in |
| 3327C | The CSV export's separator: the separator of the CSV the query read, when it read one (or several with the same separator); otherwise the list separator Windows has set for the user (semicolon on a Norwegian PC). Shown beside Export, and can be changed | **Built** (as 3323A): `SourcesElseWindows`, `SeparatorFor`. Tested. The decimal sign follows the same rule (the owner, 16 Dec 2026: B): the CSVs the query read, otherwise Windows' decimal sign; a comma-separated export always gets a point. A semicolon CSV's 12,5 is now read as a number (DuckDB's sniffer does not look for a decimal comma). Spoke-Quaero PR 1, merged 16 Dec 2026, not in a release yet; tested, not tried by hand |
| 3328A | Next after the CSV slice: MSSQL and ODBC (Microsoft.Data.SqlClient, System.Data.Odbc), covering MSSQL, Netezza (IBM's ODBC driver) and Oracle (Oracle's ODBC driver); then Snowflake and Databricks | **Built** in Spoke-Quaero (PR 2, merged 17 Dec 2026), with one change decided on the way (17 Dec 2026, the owner: "B, ODBC only"): MSSQL goes through Microsoft's ODBC driver too, not Microsoft.Data.SqlClient, because SqlClient needs `Microsoft.Data.SqlClient.SNI.dll`, which is under Microsoft's own distribution terms (use only inside the app, users must accept protective terms, indemnity), not an open licence. Alternatives looked at: SqlClient's managed networking switch (`UseManagedNetworkingOnWindows`; Microsoft calls it for testing, no non-domain Windows sign-in; not finished here), TdsLib (login only), Cosmo (`CosmoSQLClient.MsSql`: DLLs only, its repo not public, NTLM only; the owner: "We cannot use cosmo if we do not have the code"). Snowflake and Databricks are not built (slice 3) |
| 3329A | Oracle through ODBC only; nothing of Oracle's ships with the client, so the Spoke stays under one open licence. Oracle's own driver can be looked at in the Oracle slice if ODBC proves clumsy | **Built** the same way (every kind goes through ODBC). Not tried: no Oracle driver on the build PC |
| 3350A | A server's rows are copied into the DuckDB result table, so the grid, paging and export are the CSV's own (about 100 lines instead of about 300 for a second engine) | **Built**: `QueryEngine.RunServer`, `Load`. Tested on a fake reader and on a local SQL Server (300,000 rows in 4 s) |
| 3351B | "Keep as table..." keeps a result as a named DuckDB table, so a later query can join it with the CSVs | **Built**: `KeepResult`, "Kept results" in the list. Tested (a join with a CSV) |
| 3352A | One connection dialog with a Kind box (SQL Server, ODBC driver, ODBC connection text) that decides the fields; a Test button | **Built**: `ConnectionDialog`. The window opens in all three kinds; not looked at by eye. "Trust the server's certificate" is a tick on the SQL Server kind (a server with its own certificate needs it) |
| 3353A | Saved connections in `connections.json` under `Spoke-Quaero` in Application Data, without the password; the password in Windows' Credential Manager (a `Pwd=` in an ODBC text is moved there) | **Built**: `ConnectionStore`. Tested: the password never reaches the file |
| 3354A | Read-only by default, with "Allow changes" per connection; the guard looks at the words outside quotes and comments (a single select or with query, no insert, update, delete, into, exec and the like), not a parser | **Built**: `ReadOnlyGuard`. Tested |
| 3355C | A big server result: row count while it arrives, a Cancel button, and a stop that keeps nothing when the PC has under 1 GB of free memory | **Built**. Tested on a fake reader (cancel and the low-memory stop). A first guard of "memory load over 90 %" stopped every fetch on a PC at 94 %, so it is free bytes, not a percentage |
| 3356A | The server's tables and views in the left list, loaded when the connection is opened; a double-click puts the name in the SQL | **Built**: `ServerConnection.Tables` (ODBC's schema list). Tried on the local SQL Server |

Slice 3, page "Spoke-Quaero: Snowflake, Databricks and .xlsx" (17 Dec 2026), answered 3360A 3361A 3362A 3363A 3364A 3365A 3366A 3367B 3368B, every one the recommendation, and 3369B (added to the page the same day after the owner asked whether Azure and command-line tools were covered). Checked before the page: Snowflake.Data 6.6.0 (Apache-2.0, one native Rust file, about a dozen more open packages) and the Databricks ADBC driver 0.23.0 (Apache-2.0, readme says Experimental) were looked at and not taken; both makers' ODBC drivers are installed by the user.

| Card | What | State |
|---|---|---|
| 3360A | Snowflake through Snowflake's ODBC driver only; nothing of Snowflake's ships | **Built** (`ServerKind.Snowflake`). Tested on the connection text; not tried: no driver or account on the build PC |
| 3361A | Databricks through Databricks' ODBC driver only. Its licence page ("JDBC ODBC driver license") was not readable as text and has not been read | **Built** (`ServerKind.Databricks`). Not tried |
| 3362A | Two new kinds in the connection dialog with only their own fields (account, warehouse, role; host, HTTP path) | **Built**, plus "Get the driver..." to the maker's download page when the driver is missing |
| 3363A | Sign-in: Snowflake password or browser; Databricks access token or browser | **Built**. Key pair, service principal and the like are not built |
| 3364A | A browser sign-in is not remembered | **Built** for Databricks (`EnableTokenCache=0`, documented for the beta driver only). Snowflake: no setting found, so its driver may keep its own, and the dialog says so |
| 3365A | .xlsx is read by ClosedXML (no download; DuckDB's excel extension would be fetched at run time) | **Built** (`XlsxReader`). Tested |
| 3366A | Every visible sheet becomes a table, `file_sheet` | **Built** (`QueryEngine.OpenFile`). Tested, with a two-sheet file opened in the running app |
| 3367B | The header is the first row with as many filled cells as the widest row | **Built**. Tested |
| 3368B | A merged area is filled with its value below the header | **Built**. Tested |
| 3369B | Microsoft Entra ID in the browser as a third sign-in on the SQL Server kind (`Authentication=ActiveDirectoryInteractive`) | **Built**. Tested on the connection text; not tried against Azure |
| 3369C | Sign-in through the command-line tools (the owner, 17 Dec 2026: "build command-line tokens for Databricks and Snowflake", then "A: connections.toml"). Databricks: `databricks auth token` each connect, token passed to the driver, kept nowhere. Snowflake: its CLI gives the ODBC driver no token, so Quaero reads the named entry of the CLI's `connections.toml` each connect. Azure CLI tokens not built: asked for on 17 Dec 2026 and then decided A (not built, the browser sign-in of 3369B stays), because Microsoft's ODBC driver takes a token only through the `SQL_COPT_SS_ACCESS_TOKEN` attribute, which .NET's `OdbcConnection` cannot set; the ways round it were Microsoft.Data.SqlClient (Microsoft code in the zip) or an ODBC layer of our own | **Built** in Spoke-Quaero PR 5 (merged 17 Dec 2026), released in Spoke-Quaero v0.1.4. Tested with a fake CLI and a sample file; not tried against a real account or a live driver |

Slice 4, page "Spoke-Quaero: a fuller SQL window" (17 Dec 2026, the owner: "yes, a" to a gap list against HeidiSQL), answered 3370B 3371B 3372A 3373A 3374A 3375A 3376K 3377B, every one the recommendation. 3375A carries the owner's note: "Remember to show a progress animation for all longer processes, and also give the elapsed time." 3377B: two slices.

| Card | Decision | State |
|---|---|---|
| 3370B | Query tabs with their own SQL, target and result, kept between runs; `.sql` files open as tabs, Save SQL, a prompt when closing a changed file | **Built** in Spoke-Quaero PR 6 (merged 17 Dec 2026, released in v0.1.4). Tested; run through UI Automation, not by hand |
| 3371B | The SQL box gets colours and completion (SQL words, names of opened files' tables and columns, server tables already opened); needs an editor control (AvalonEdit, MIT) | **Built** in Spoke-Quaero PR 7 (merged 17 Dec 2026, released in v0.1.4). It builds and runs on .NET 10 (the editor opens in the app); the colours and the completion list not looked at on screen; matching brackets (in 3371A's text, not B's) built on the owner's word in Spoke-Quaero PR 9, merged 17 Dec 2026, released in Spoke-Quaero v0.1.5 (zip and SHA256SUMS, hash checked by downloading back); shading not looked at on screen |
| 3372A | History: the last 500 runs in a file on this PC, a History window with Use and Clear | **Built** in PR 6. History window not looked at by eye |
| 3373A | The tree goes down to columns and types, for servers, files, sheets and kept results; a double-click on a column inserts its name | **Built** in PR 6. Files tested and run; a real server's column call not tried |
| 3374A | Click a column header to sort the whole result; DuckDB sorts the stored result; Export keeps the order shown | **Built** in PR 7. Tested; header clicks run in the app through UI Automation |
| 3375A | Cancel for every run, long DuckDB queries included; a moving bar and elapsed time for every longer process | **Built** in PR 6. Cancel tested on a long query in code, not by hand |
| 3376K | No row editing; keep read-only | Kept as is |
| 3377B | Two slices: first tabs, history, tree, Cancel; second the editor and grid sorting | Slice 1 = PR 6, slice 2 = PR 7, both merged 17 Dec 2026; released with PR 5 as Spoke-Quaero v0.1.4 on 17 Dec 2026 (zip and SHA256SUMS, hash checked by downloading back; the zip is 86.2 MB, 0.2 MB more than v0.1.3, after keeping AvalonEdit's Windows Forms out of it) |

Page "Snowflake and Databricks in Roda" (17 Dec 2026, after the owner said he uses them "mostly notebooks and the web consoles, also CLI and AI", not a SQL editor), answered 3680B 3681C 3682B 3683A 3684B 3685A. **All decided, not built:**

| Card | Decision | State |
|---|---|---|
| 3680B | The Data room (3322B) is built now, with a tile per Snowflake or Databricks entry and Quaero's window beside it. Not the Machines panel (A) and not plain launchers (C); a later pass can show the same entries in the Machines panel | **Built** in slice 1 (Roda PR 427, merged 17 Dec 2026). Tested on the rules and the saved text; the room was not seen on a screen (it needs a second monitor); Quaero's window beside it not built |
| 3681C | A choice on each entry, "Open in: Roda window / my browser", with the browser as the default until a console has been tried in a Web page room. Not yet checked: that either console and its sign-in popups work in WebView2 | **Built** in slice 1 (Roda PR 427, merged 17 Dec 2026). Tested on the rules and the saved text; the room was not seen on a screen (it needs a second monitor); the Roda window per environment not tried against either console |
| 3682B | Saved places on each entry: a name and a pasted web address (notebook, dashboard); Roda only remembers where they are | **Built** in slice 1 (Roda PR 427, merged 17 Dec 2026). Tested on the rules and the saved text; the room was not seen on a screen (it needs a second monitor): add, change and remove places on the strip |
| 3683A | Roda finds each command-line tool (Databricks CLI, `snow`, `az`), shows found or not and the version, links the official download page for a missing one, and opens a terminal for an entry with the right profile chosen. Nothing downloads without a yes (411) | **Built** (Roda PR 433, merged 17 Dec 2026): a Terminal button (Snowflake and Databricks tabs) and a Tools button on the strip. The profile is matched by host in `~/.databrickscfg` (a named profile beats DEFAULT; none or several: DATABRICKS_HOST is set), the connection by account in `connections.toml`; no match: a plain terminal. Tested on the matching and the command; not seen on a screen, `snow` not installed here, not tried against real accounts |
| 3684B | A button on a Quaero result, "Save for an AI tool": the result is written to a file (CSV or Parquet) in a folder chosen, and the path is copied. An MCP server for Quaero (C) not wanted now | **Built** (Spoke-Quaero PR 10, merged 17 Dec 2026; not released, no v0.1.6): CSV or Parquet chosen beside the button, folder picker, path on the clipboard. Tested on the Parquet file; the picker, clipboard and layout not seen on a screen |
| 3685A | Quaero's own Snowflake and Databricks features stay as they are, no more work | Kept as is |

Page "The Data room: two rows of tabs" (17 Dec 2026, the owner: "We need one row of tabs for each room space, and then those get a new set of tabs for each server they are logged on to"; "for the subtab, say snowflake, we need to make and edit links easily, so we can log on to the different environments"), answered 3686B 3687B 3688B 3689A. This replaces the layout of 3680B's first idea (accounts as plain pages). **Decided, not built:**

| Card | Decision | State |
|---|---|---|
| 3686B | Row 1 of the Data room holds tabs you add, each with a kind (Snowflake, Databricks, Other); Other is a plain web address with no command-line tool or terminal button | **Built** in slice 1 (Roda PR 427, merged 17 Dec 2026). Tested on the rules and the saved text; the room was not seen on a screen (it needs a second monitor) |
| 3687B | Row 2 is the environments of the chosen tab (test, production). A "+ link" tab and a pencil on each tab open one box (name, address, open in); right-click changes or removes. In addition Ctrl+V of a web address in the clipboard, with the room in front, adds an environment named after the host; double-click on a tab renames it | **Built** in slice 1 (Roda PR 427, merged 17 Dec 2026). Tested on the rules and the saved text; the room was not seen on a screen (it needs a second monitor); Ctrl+V works while the focus is on the tabs, not inside a page |
| 3688B | A sign-in store of its own for each environment, so Test and Prod can be different users at once. Not yet tried: that either console works with a store per environment | **Built** in slice 1 (Roda PR 427, merged 17 Dec 2026). Tested on the rules and the saved text; the room was not seen on a screen (it needs a second monitor); not tried that either console works with a store per environment |
| 3689A | An environment's saved places (3682B) are a strip of small buttons under row 2: Console first, then the places, then Terminal; no third row of tabs | **Built** in slice 1 (Roda PR 427, merged 17 Dec 2026). Tested on the rules and the saved text; the room was not seen on a screen (it needs a second monitor); the Terminal button came with 3683A (PR 433) |

Also built in PR 4, on the owner's word (17 Dec 2026, "remember to use the Roda design principles on the windows"): Jost, 45° cut corners (`CutBorder`), raised/lit/pushed-in buttons and thin double rules in Spoke-Quaero's windows. Not looked at by eye. Command-line tool links (Azure CLI, Databricks CLI, Snowflake CLI, SnowSQL) are in its README ("keep download links for the CLIs handy").

The six cards below, 3350A-3356A, were first numbered 3330-3336 on the decision page (answered 17 Dec 2026 as 3330A 3331B 3332A 3333A 3334A 3335C 3336A) and renumbered 3350-3356 the same day (first to 3340-3346, which the ScummVM claim took), because the Games controllers claim already held 3330-3339. The answers and letters are unchanged.

The slices:
1. CSV: open a CSV (Open, drag and drop, or on the command line), SQL on it with DuckDB, the scrolling grid, export to
   CSV and .xlsx (3322A-3327C). Then Roda's side: the submodule, "CSV/SQL..." in the Tools box, greyed with the reason
   when the program is missing, and the part on the Spokes page.
2. MSSQL and ODBC (3328A, 3329A, 3350A-3356A), with secrets in Windows' credential storage until Spoke-Ego exists.
   Built 17 Dec 2026 (Spoke-Quaero PR 2) and released as v0.1.2 the same day.
3. Snowflake and Databricks; .xlsx in. Built 17 Dec 2026 (Spoke-Quaero PR 4, cards 3360-3369, below), merged and released as v0.1.3 the same day.
4. After: DuckLake (decision A), the ReoGrid sheet on the same CSV files, the Data room (3322B), the gaps G3-G6 in
   INSPIRATION-VALUE.md.

## 3ba. Planned: the info room on an old Android phone, by feeding PhoneBox's agent (17 Dec 2026, questions 3660-3669)

The owner, 9 Dec 2026: "to use an old android phone as an infoscreen - like a 'info room'" (`INSPIRATION.md`, "Info screen
on an old Android phone: PhoneBox"; `INSPIRATION-VALUE.md`, row 11). Decided 17 Dec 2026: "A: Feed its agent". PhoneBox
runs as a program of its own, and Roda feeds it; nothing of PhoneBox is ported into Roda. This also covers gap G15
(events out of Roda, read-only first). The open choices are on a decision page (questions 3660-3669, claimed in
`docs/action-centre-handover.md`).

**What PhoneBox is** (checked on GitHub, 17 Dec 2026, release v0.11.6 of 16 Dec 2026): ersinkoc/phonebox, MIT (its
LICENSE file), about 17.5k stars, several releases a day. The old phone runs PhoneBox's Android app (Kotlin and a
WebView, Android 5.0 or newer, sideloaded APK). The PC runs PhoneBox's agent (.NET 10, a tray icon on Windows, settings
and a layout editor at `http://127.0.0.1:8765`). They talk over USB (adb reverse) or, when switched on, over Wi-Fi or
Tailscale. Every page is a 12 x 6 grid of widgets; the agent already reads CPU, GPU, RAM, disks, media, AI quotas and
AI sessions itself.

**What Roda found that settles the route** (each read in PhoneBox's repository on 17 Dec 2026):

| Fact | Source | What it means for Roda |
|---|---|---|
| Each release carries `SHA256SUMS-<version>.txt` listing every asset, among them `PhoneBoxAgent-<version>-win-x64.zip` (75 MB) and `PhoneBox-<version>-win-x64-setup.exe` (52 MB) | release v0.11.6, downloaded and read | Roda's part checks (2319A) apply unchanged: `Releases.Sums` takes any `SHA256SUMS*` name. The agent zip fits the part flow as scrcpy's zip does. Not code-signed (`INSPIRATION.md`), so no `"signer"` |
| From the same PC, `POST /api/push/{key}` and `POST /api/notify` need no key. Other machines use `https://<pc>:8766` with the webhook key | `docs/GUIDE.md`, "Webhooks" | Roda pushes to `127.0.0.1:8765` and stores no key. The push-key question needs no card |
| A pushed value is text, a number or JSON with `value`, `title`, `sub`, `level` (ok, warn, error), `items` (a list) and `ttl`; at most 64 KB and 200 keys; values survive a restart of the agent | `docs/GUIDE.md`, `PushStore.cs` | Roda's alerts fit one key as a list with levels; PhoneBox's built-in "Pushed value" widget shows it with no code on the phone |
| `/api/notify` takes `title`, `text`, `level`, `vibrate`, `sound`, `wake`, `page`: a toast on the phone | `docs/GUIDE.md` | An urgent Roda alert can wake the phone |
| The agent brings no adb. It looks for one in its `adbPath` setting, then PATH, the Android SDK folder and winget's `Google.PlatformTools`; PhoneBox's own setup installs adb with winget when none is found | `AdbReverse.cs` (`FindAdb`), `setup.ps1` | Roda can point the agent at the adb in its scrcpy part, so one adb runs |
| The agent restarts an adb server that has not answered for a minute (`adb kill-server`, then ends the adb process) | `AdbReverse.cs` (`RestartAdbServerAsync`) | With one adb this cuts a hung server for both; scrcpy's session drops then. Only when hung |
| Settings live in `config.json` (in `%APPDATA%\PhoneBox`, or the file named by `--config`); edits by hand are picked up on the next request | `Config.cs`, `docs/GUIDE.md` | Roda can write `adbPath` and keep the agent's settings in Roda's folder |
| Plugins (widgets in a folder) do not run on Android 9 or older, nor on a low-memory Android 10 | `docs/GUIDE.md`, "Plugins" | A ready-made Roda plugin would not show on many old phones; the built-in widgets do |

**The adb risk** (asked to check): two adb programs of different versions fight over the one adb server on port 5037.
That is adb's own behaviour (a client that finds a server of another version stops it and starts its own), known, not
tried here. It happens only if PhoneBox finds another adb than the one in Roda's scrcpy part, for example the one
PhoneBox's own setup installs with winget. Pointing the agent's `adbPath` at scrcpy's `adb.exe` avoids it (question
3664).

**Steps** (a plan, not cards; the choices are 3660-3669):

| Step | What | Where |
|---|---|---|
| I1 | PhoneBox's agent as a part in `spokes.json`, from ersinkoc/phonebox's own releases, checked against its SHA256SUMS | Roda (`spokes.json`) |
| I2 | Roda starts the agent with its settings in Roda's folder and `adbPath` set to scrcpy's adb | Roda |
| I3 | Roda pushes its alerts (the status panel's, Vigil's among them) and a first set of values to `127.0.0.1:8765` | Roda (`Roda.ActionCentre`) |
| I4 | Where a person first meets it, and how the phone gets its page | Roda, after the page |
| I5 | Later: the next values (rooms, machines, Code room jobs), MQTT, and pushes from Spokes | Roda and Spokes |

Not tried: anything on a real phone or with the real agent running.

**Answered 17 Dec 2026** (page "Roda: the info room on an old phone", outside the repo; the owner: "3660B 3661B 3662C 3663A
3664A 3665A 3666B 3667A", every one the recommendation):

| Card | Decided | State |
|---|---|---|
| 3660B | Roda sends its alerts (the status panel's, Vigil's among them) as one list, plus two values: whether do not disturb is on, and how many updates are waiting. Rooms and running machines come in a later slice; no hardware readings (PhoneBox reads those itself) | **Built 17 Dec 2026** (`InfoScreenFeed`, keys `roda-alerts`, `roda-dnd`, `roda-updates`; updates waiting = programs offered + parts with an update + Roda itself). Tested with a fake agent; not run against the real one |
| 3661B | Alerts show as a list on the phone; urgent ones also pop up, vibrate and light the screen. Alerts held by do not disturb wait, as in the status panel; an alert dismissed in Roda leaves the phone | **Built 17 Dec 2026** (`/api/notify` with `wake`, once per alert; what the agent did not take is sent again at the next change). Tested with a fake agent |
| 3662C | Both: a row "PhoneBox" on the Spokes page, and a line in the Phone room, "Use an old phone as an info screen", whose Get button adds the same part; the line goes once PhoneBox is there | **Built 17 Dec 2026**: the part `phonebox` in `spokes.json`; the line is in the Phone room's foot (not while pairing). Not looked at on a screen |
| 3663A | The agent zip as a Roda part (`PhoneBoxAgent-<version>-win-x64.zip`), in Roda's folder, updated by Roda's "Check for updates", its settings kept beside it (`--config`) | **Built 17 Dec 2026**: into `C:\Roda\PhoneBox`, settings in `C:\Roda\PhoneBox settings` (outside the part's folder, which an update empties). Not fetched for real yet. An update or a removal first ends the agent that runs from the part's folder (PhoneBox has no stop command; its `/api/restart` starts it again from the same files), and Roda starts it again when the part has changed, sending every value again (`InfoScreenAgent.StopAsync`, built 17 Dec 2026; not run against the real agent). PhoneBox keeps its pushed values in `%APPDATA%\PhoneBox\data.json` whatever `--config` says |
| 3664A | Roda sets the agent's `adbPath` to the adb in Roda's scrcpy part; PhoneBox needs the scrcpy part, and Add fetches both | **Built 17 Dec 2026**: a new optional `"needs"` in `spokes.json`; Add asks for the needed part first. `adbPath` is written before the agent's first start. Tested (list rules); the Add itself not run |
| 3665A | Roda starts the agent at its own start when the part is there, uses a running agent if there is one, and leaves it running when Roda closes or restarts | **Built 17 Dec 2026** (`InfoScreenAgent.StartAsync`, from `Program.cs` when the alert store starts and when the part is added). Not run |
| 3666B | Roda adds a ready "Roda" page to PhoneBox's settings once, the first time it starts the agent: the alerts list and the two values, beside PhoneBox's own clock and CPU | **Built 17 Dec 2026** (`InfoScreenSettings.WithRodaPage`, once, after the agent has written its own pages, only for an agent started with Roda's settings). Tested on JSON; not run against the agent |
| 3667A | Roda calls it an **info screen** ("Use an old phone as an info screen"); "room" stays the word for a left-bar tab | **Built 17 Dec 2026** (the Phone room's line, in English and Norwegian) |
| 3668C | PhoneBox's app goes onto the phone only when the person presses a button in the Phone room, "Put the PhoneBox app on the phone" (the line that offered Get PhoneBox once the part is there). Roda never offers it by itself (the owner, 17 Dec 2026: "the A is too easy to misunderstand, especially when we do android screen mirroring"; A was his first answer, changed to C minutes later). Found in PhoneBox's source (v0.11.6, 17 Dec 2026): the agent installs its own app (`POST /api/phone/install`, local only: downloads PhoneBox-<version>.apk, checks it against the release's SHA256SUMS, `adb install` for the user on the screen) on USB phones whose `pm path net.oxog.phonebox.deskpanel` is empty; it never does so by itself. Roda reads `/api/info` (`appMissing`, `unauthorized`, `devices`) and either asks the agent to install, or says what to do: turn on USB debugging and plug in a cable, or tap Allow on the phone | **Built 17 Dec 2026** (`InfoScreenPhone`, `InfoScreenAgent.PutAppOnPhoneAsync`, the Phone room's line, English and Norwegian). Tested: which state `/api/info` is read as, and that each state says what to do. Not run against the real agent or a phone; a phone on Wi-Fi ADB is not used by the agent unless "Phone to use" names it (USB only) |

## 3bb. Decided: web apps in the Programs menu (21 Dec 2026, cards 3910-3912, all answered)

The owner, 21 Dec 2026: "We should at least think of a way to add web apps to the start menu. Either marking them or making a second tab." Page "Roda: web apps in the Programs menu" (outside the repo). Answers: **3910C, 3911A (Helium+Ego), 3912B**. Prompted by https://github.com/HeyPuter/everything (about 50 browser apps; see `INSPIRATION.md`), but any web address can be a web app.

A web app is a shortcut in the user's Start menu folder "Web apps", as an Android app is one in "Android apps" (2651A): the menu, its categories, pins, search and Windows' own search find it. It starts `Roda.exe /web-app <address> <name>`, which opens the address in a window of its own on Roda's one web engine and needs no running Roda. The Web page room's pages are a different thing: they belong to a feature desktop and open with it.

| Card | What | State |
|---|---|---|
| 3910C | Web apps are marked now: a small globe on the icon, "Web app" on hover (like the Android dot, 2650A). When the slider of 2730A-2735A is built they move to a stop of their own, "Web", and the mark stays as the search tag | **Mark built and seen in the Roda-Test VM, 21 Dec 2026** (`ApplicationInfo.IsWebApp`, `ProgramsMenu.xaml`; a globe on the icon). Found there: the menu's duplicate rule hid all but one web app, because they all start Roda.exe (fixed: Roda.exe is a "host" in `ProgramFilter`). The Web stop waits on the slider (not built), and bends 2732A's rule that a stop is named after a system |
| 3911A | A web app opens in Roda's own window by default, with a switch per entry, "Open in: Roda window / my browser" (3681C). The owner's note beside the answer: "Helium+Ego" | **Built 21 Dec 2026 and tried in the Roda-Test VM** (`WebAppLauncher`, `WebPageWindow` with Windows' own frame; "my browser" and Reload come from the Web page room's box; Roda's own window and the browser's app window both opened the Notes app). The demo apps ask for a Puter sign-in ("Saved as files in your own Puter cloud"), so they are not use-at-once. Not built: the note, read as "where a site needs your own sign-ins, the browser is Helium, and Spoke-Ego holds them" (3ae, 3850A: OAuth browser sign-in is not in Ego v1). The browser for "my browser" is still the default one if Edge or Chrome (2156A) |
| 3912B | Roda offers a short list of web apps, each opened and seen working first, in the Programs menu's install mode (a "Web apps" group with tick boxes; ticking adds an entry, nothing is downloaded) | **Built 21 Dec 2026 and tried in the Roda-Test VM** (`web-apps.tsv`, `ProgramOffer.IsWeb`): Chess, Checkers, Backgammon, Sudoku, Solitaire, Whiteboard, Spreadsheet and Documents from HeyPuter/everything, each used in Chrome first (the games play at once; Spreadsheet and Documents say "Sign in to save"; Tasks and Notes need a Puter sign-in first and are left out). In the VM, ticking Chess and Checkers added both, and Chess played in Roda's window. Not tried: the other six in Roda's window; the licence column is the repository's (MIT), not read per app. Adding by address is built and tried in the VM: edit mode, "Add a web app...", the Web page room's box, then the shortcut with the site's own icon (the PNG its page names, else `/favicon.ico`); the same address added again replaces the old entry; the bin removes a web app (the shortcut only) |

**The Programs menu's pages (23 Dec 2026, cards 4220-4223, decided in the chat from mockups, "Build it").** The owner: "it does't feel like different tabs of the same menu", and Programs, Edit and Install "are not exactly three equal choices to put on a toggle switch". Tried in a test VM at 1024x768, 23 Dec 2026: Edit and its drags, the Install page and its check of the PC, a web app added by address and opened both ways. Not tried: large screens, installing a program from the new page, a real mouse wheel (none reached the VM). Found there: a web app crashed on opening in Roda's own window since the shared button styles (21 Dec 2026), fixed in `WebAppLauncher`.

| Card | What | State |
|---|---|---|
| 4220 | Wider before taller: a new column starts at about half the screen's height; taller only when the width runs out or one category needs it. Changes 2375B's "fewest columns that fit". RodaPE keeps 2375B | **Built 23 Dec 2026** (`ColumnPacker.WideRoom`) |
| 4221 | Edit is a button of its own at the lower right, "Done" while it is on, with what edit mode does beside it | **Built 23 Dec 2026** (RodaPE too) |
| 4222 | Install is a page of its own with a Back button. Programs already on the PC stay in their place, greyed and marked "installed", so nothing moves when Roda has read the PC's programs (they were left out before) | **Built 23 Dec 2026** |
| 4223 | A web app is added by its address, in the last line of the Install page's Web apps box; its name and icon come from the site. Replaces "Add a web app..." in edit mode and the Web page room's box there (3912B). "Open in my browser" (3911A) is on the app's right-click menu. Reload is no longer offered for a web app; a shortcut made with it keeps it | **Built 23 Dec 2026** |

## 3bc. Decided: the task manager, a Tasks menu and window (21 Dec 2026, questions 3960-3968, all answered)

Answers, 21 Dec 2026: **3960A 3961A 3962A 3963A 3964A 3965A 3966C 3967A 3968A**, every one the recommendation except 3962, where the page's later recommendation was D (PID shown from the start); the owner's answer was A. **Changed 23 Dec 2026 to D** (the owner: "the task window is not showing pid", "that was a mistake"): PID shows from the start.

The owner, 21 Dec 2026: "I want a task manager in the top menu bar", styled on the Machines and Programs menus with "a small graphic of CPU, RAM, disk etc." at the top; then: "We need to sort by start time/running time, be able to kill tasks gracefully/by force, and list tasks and subtasks. I would also think it is nice to have a start admin prompt from this window." Roda is a shell: it needs a task manager of its own (cards 3170-3179, 3173B: Roda's own Ctrl+Shift+Esc key). The target is LiberNT amd64 ("We will be building this on LiberNT").

**Starting point, 21 Dec 2026 (the owner: "I think the Nabiz is the best starting point so far"):** NABIZ, https://github.com/Alperendmr/NABIZ-Advanced-Task-Manager, MIT, C# WPF net10, read at commit `6e851f4`. Its notice is in `THIRD-PARTY-NOTICES.md`. Only its disk reader is ported so far. Licences read first, the rule from here on (a candidate's LICENSE before its README or code): **Awam** (MITNC-1.0, "MIT + NO CLAUDE"), **Nax-TaskManager** (source-available, section 9 bars Anthropic and its tools) and **power_task_man** (MITNA-1.0, "MIT + NO ANTHROPIC") bar Claude from reading, copying or using the code: out, and Awam's note in 3aw is withdrawn. **hallow-tasks** (Dom428) and **Run-Manager** (mostakim99m) have no licence: ideas only (GPU per app, an Impact sort; a startup list over the registry, the Startup folders and Task Scheduler for Vigil). Clean MIT, not yet read for code: **win-task-blocker** (irvingngr: process blocker, startup manager, hosts editor; ideas for Vigil), ProcX, p3k22's Task Manager for Win10, ProcessNetMonitor (licences from search snippets, unconfirmed).

| Job of a task manager | State (21 Dec 2026) |
|---|---|
| Load graphs: CPU, memory, disk, last minute | **Built** (first slice, `src/Roda.MenuBar/TaskMenu.cs`, `TaskPanel.cs`, `src/Roda.InfoStamp/SystemLoad.cs`, `DiskLoad.cs`); uncommitted on branch `claude/task-manager-menu`. Disk is only the busiest disk's active time; no GPU, no network. Seen as a picture from a test program, not in the running bar |
| The busiest programs by CPU, by memory and by disk | **Built**, six rows each, grouped by program name, from the same readings as the Tasks window (23 Dec 2026, 4211). Memory is now the private working set. Disk is the bytes each program reads and writes; Windows counts reads from its file cache and from pipes there too, so it is close to the disk use, not exactly it. Programs under 0.1 MB/s are left out |
| List of all tasks, with subtasks (tree) | **Built 21 Dec 2026, uncommitted** (3960A, 3961A): `src/Roda.MenuBar/TaskWindow.cs`, readings in `src/Roda.InfoStamp/TaskList.cs` (own `NtQuerySystemInformation` reader: parent, start time, private memory), tree in `TaskTree.cs`. Opens from the menu's "Open all tasks" button and Ctrl+Shift+Esc (Windows may keep that key for itself: not tried). Seen as a picture from a test program (491 tasks), not in the running bar |
| Sort and search, start time and running time | **Built** (3962A): click a header; search by name or number; PID shows from the start (3962D, 23 Dec 2026), Started, Path, User and Publisher are on the header's right-click; an arrow marks the sorted column (4213) |
| End a task gently or by force, end a tree | **Built, ending not tried on a real window** (3963A): End task asks the windows to close (a task without one says so), End now stops it, "End the whole tree" on right-click, Delete key. Tested with real child processes |
| Guard against ending the wrong task, Roda itself included | **Built** (3964A): core Windows tasks refused, Roda, services and system tasks asked first; the start time is checked, so a reused number is never ended |
| Rights: end other users' or system tasks | **Built, not tried** (3965A): on "access denied" it offers "Try as administrator" through one elevated PowerShell. Whether UAC exists on LiberNT: to test |
| Run new task, admin prompt | **Built, not tried** (3966C, 3967A): Run new task box with an "as administrator" tick, Admin prompt button; PowerShell 7 if found on PATH, else Windows PowerShell 5.1. Roda's own code uses `cmd.exe` in four places (the clock's time sync, .bat/.cmd files in the data desktop, deleting the old folder after a folder move, one default menu entry); none is needed for the prompt |
| Hung program ("not responding") | **Built**: shown on the row (`IsHungAppWindow`); no button of its own |
| Details: PID, path, user, parent, publisher, start time | **Built**: PID, started and running for; path, user and publisher 25 Dec 2026 (3962A, on the header's right-click, read only while shown). The publisher is the company the file names, its signature is not checked. Without administrator rights Windows does not tell who runs other users' tasks and services: the cell is empty. The parent is the row above in the tree. Not tried in a running Roda |
| Priority, affinity, suspend | **Not built**, lowest priority |
| Services, startup apps, network connections | **Not built**; services and startup overlap the Vigil startup doctor (2514A, not ported) and the Startup list window (3220A-3226A) |
| Open Windows' own Task Manager | **Built** (button); its fate is 3968 |

**On LiberNT (read from the notes of the 21 Dec 2026 runs, not re-measured here):** Roda runs as a program and as the Winlogon shell; WPF works (software rendering only); a click in Roda's menu started LiberNT's own `taskmgr.exe`; WMI and Bluetooth are "not implemented", so a WMI-based reading (as NABIZ's GPU counters) cannot be relied on. **Not tested on LiberNT:** the pdh.dll disk counter (`DiskLoad`), `Process.GetProcesses` with start times, `NtQuerySystemInformation` class 5, graceful close, UAC and elevation, PowerShell 5.1 and 7, `cmd.exe`. A reading that is not available shows a dash, never a false zero (today `SystemLoad` writes 0 when the disk counter gives nothing: to fix).

**One home for the load (23 Dec 2026, 4210-4212).** The owner, on the CPU and RAM item beside the Tasks menu: "I feel these two overlap", then "Keeping one as a gauge is a half-assed decision. Only one of these will remain".

| Card | What | State |
|---|---|---|
| 4210 | The CPU and RAM item is removed. The Tasks button's icon is three live bars, CPU, memory and disk, each on a faint track, in one colour, instead of the still line graph; the tooltip gives the three numbers. Answer: "Three bars" | **Built** 23 Dec 2026: `src/Roda.MenuBar/LoadBars.cs`. A saved bar layout that still names the item keeps everything else (tested) |
| 4211 | "Busiest by disk" as a third list in the Tasks menu, under the disk graph; "Nothing is using the disk" when quiet | **Built** 23 Dec 2026: `TaskPanel.cs`, `TaskTree.Busiest` |
| 4212 | The menus on the bar's left side can be reordered among themselves by dragging in the Arrange window. Proposed with it: the Roda wheel stays first; the menus do not cross to the right side or the status panel | **Built** 23 Dec 2026 and tried in a Hyper-V VM (a drag, the menus after it, a Windows restart, the reset): a row of its own, "Menus on the left", at the top of the Arrange window and of the Menu Bar page's board (4217A; 4217B, a first group in the bar's row, not taken). The wheel is drawn faded and stays first; a click gives Move left and Move right; menus that are switched off are not shown. Saved with the right side's order (`MenuBarItemOrder`), so an older saved layout loads with the menus in their usual order. RodaPE keeps its fixed order |
| 4213 | The Tasks window in Roda's look (the owner: "It has the 1998-look"; of the mockup: "much better"): own title bar, headers over the double line with an arrow on the sorted one, flat rows with the program's icon and own name (2592A), a thin bar under figures that stand out, "0 %" and not "0,0 %", End task and End now at the foot beside the task they end, questions in Roda's own dialog. Windows' few tasks without a file have plain names ("Compressed memory") | **Built** 23 Dec 2026: `TaskWindow.cs`, `TaskWindowStyles.xaml`, `TaskPrograms.cs` |
| 4214 | Three graphs at the foot: CPU, memory and disk of the chosen task over the last five minutes, from when the window opened; the same figures as its row | **Built** 23 Dec 2026: `TaskHistory.cs`, `Sparkline.cs` |
| 4215 | Groups: Everything, Your programs, Roda, Windows; a tile each with the sums (the owner: "approximations are close enough"), a stripe in the group's colour on its rows, a press shows only that group and its graphs. Told by where the program file lies | **Built** 23 Dec 2026: `TaskFiles.cs` |
| 4216 | Groups of one's own: "Put in group" on a program, "+" at the end of the tiles, which then scroll sideways; right-click a tile to rename or remove it. A program is known by the name it gives itself, is in one group only, and brings what runs from its own folder (Steam's helpers and games) | **Built** 23 Dec 2026: `OwnTaskGroups.cs`, saved in the settings (`TaskGroups`) |

Order of work once answered: (1) a process snapshot (PID, parent, start time, path, private memory, CPU share, responding) with tests, and the fixes above; (2) the Tasks window with tree and flat list, sort and search; (3) End task, End now, End tree with the guards and the admin retry; (4) the admin prompt and Run new task; (5) hung programs, details, services, startup, network.

## 3bf. Decided: web games from Roda-Games in the Games room (21 Dec 2026, cards 3950-3955, all answered)

The games are two parts from https://github.com/Erlbon/Roda-Games: LittleJS Arcade by Frank Force and Simon Tatham's Portable Puzzle Collection. They play without the internet once they are on the PC. A third part is the owner's own pinball table, East Delta: The Africa Airship (https://github.com/Erlbon/East-Delta).

**Changed 23 Dec 2026, the owner: "yes, one Web Games tab with East Delta in it."** One tab, "Web Games", holds every package's games together; this replaces 3950B and 3951 below. The line under a picked game says whom it is from. With some packages missing, "Add more games" at the foot of the shelves gets those only.

Page "Roda: web games in the Games room" (outside the repo; it numbered these 3930-3934). Answers: **3950B, 3951 "LittleJS" and "Puzzles" (typed), 3952B, 3953A, 3954A**.

| Card | What | State |
|---|---|---|
| 3950B | Two new tabs on the Games room's switch, after DOS: one for each package. The page drew the split by kind ("Puzzles" and the rest); with the typed names it is read as one tab per package, so LittleJS's own puzzle games are on the LittleJS tab | Replaced 23 Dec by one Web Games tab. Built, seen in the test VM 23 Dec |
| 3951 | The tabs are called "LittleJS" and "Puzzles", the projects' own names | Replaced 23 Dec: the tab is "Web Games" |
| 3952B | Shelves by kind, each game a card with a picture of its own board, made when the package is built. The packages' shelves of the same kind are one shelf | Built, seen in the test VM 23 Dec. East Delta has its picture from v0.1.1 (23 Dec), which also put it under Apache 2.0 (the owner: "Yes, Apache 2.0") |
| 3953A | Only the finished games, 79 in all: the three that copy a famous game and the 21 their maker marks "Under Construction" are left out | Released as Roda-Games v1.0.0 (21 Dec) and v1.1.0 (22 Dec, new graphics) |
| 3954A | The tabs are always there; with no games, one "Add the games" button gets every part after one question that gives the size (411) | Built; in the test VM 23 Dec all three parts came down from their releases (Roda-Games v1.1.0, East Delta v0.1.0) and the games showed at once. On 21 Dec one part had failed because Windows refused to rename a folder just unpacked into; the part installer now waits and tries again |
| 3955 | The Games room's switch and tab strip take the theme's bar colour (answered in chat: "Theme's bar colour"). Their text already followed the theme, so a light theme's was unreadable on the library's dark ground | Built, seen in the test VM 21 Dec in Dark and Metal Light |

A game opens in a tab inside the window (3703A), never full screen (3706A), and one click picks it (2240B). Desktop build only. The menu over a running game (3980A, Ctrl+Alt+Home) works over a web game too. Played in the test VM 23 Dec: 2048, and East Delta (plunger, flipper, score); Flood was only opened. Not tried: a gamepad, sound and muting, and Metal Light since 21 Dec. East Delta has no gamepad control of its own.

## 3bg. Decided: a ScummVM game's music in the Games room (23 Dec 2026, cards 4224-4226, all answered)

The owner: "I want to have the option to click on a scummVM game and get the list over the music it contain, so we can play it at our leisure - a playlist, if you will", the same for sound effects, and "The trick here is not having to extract everything beforehand, just to list it." Page "Roda: a game's music" (outside the repo). Answers: **4224A, 4225A, 4226A, "add your suggestions"**.

| Card | What | State |
|---|---|---|
| 4224A | A Music button on the game's line. It fills the big space above the game with the player; pressed again, the name is back | Built |
| 4225A | A switch, Music and Effects. The games do not say which is which, so notes shorter than 20 seconds go under Effects, with the recorded sounds | Built |
| 4226A | The playlist is the game's own list, top to bottom, with a tick on each track; Roda remembers the ones taken off. Own playlists across games (4226B) can come later | Built |

The suggestions, also built: a track with only a number is "Track 33", and the pencil gives it a name Roda remembers; the music goes on when another game is picked or the room is left, and pauses when a game starts from the Games room; the next track follows by itself, an effect is heard once; the wedge is the PC's own volume; the button shows only on games Roda can read; nothing is written in the game's folder.

Spoke-Otium reads the files (0.1.0.2). Read so far: Monkey Island 1 (CD) and 2, Fate of Atlantis, Day of the Tentacle, Sam & Max, The 7th Guest. Every sound it lists in those six, 876 in all, was made into a playable file on 23 Dec 2026. The notes are played by the FluidSynth that comes with DOSBox Staging, with the SoundFont from the settings or GeneralUser GS; the player offers the part that is missing. Monkey Island 2 and Fate of Atlantis were written for an MT-32, so they sound close, not the same.

Tried in the test VM on 23 Dec 2026: the list, the switch, a tick and a name that are still there after a restart, Next past a track with no tick, getting DOSBox Staging from the player, and the pause when a game starts. The VM has no sound device, so playing was tried outside Roda only, on a PC with speakers. Windows plays Ogg files only with a codec pack, so Otium decodes the CD tracks of Monkey Island 1 with NVorbis (MIT; the owner, 23 Dec 2026: "Add NVorbis"). Not built: sounds a game has only for an AdLib card (about 50 short ones in Monkey Island 2); the effects in the talking versions' voice file, which are mixed with the voices; the person's own MT-32 ROMs for this player. A web game started from the library (3bf) pauses the music too; built 23 Dec 2026, not tried in the VM. Other games to read later: The Dig, Full Throttle, Curse of Monkey Island, the games before Monkey Island, and Sierra's.

## 4. Later (ask again when this list is planned)

- Facebook reels played inside the chat itself (the owner, 22 Dec 2026). Built so far: a play button on the message opens Facebook's player in a window of its own, which plays a public reel with no sign-in (tried 22 Dec 2026). Inside the bubble needs a web view that draws in Garrio's see-through window: WebView2CompositionControl, which needs a newer Windows target than Roda builds for. Not tried: a `share/r` link.
- Roda's own internal chat between your machines (the owner, 22 Dec 2026: "let Roda has its own internal IM client - to communicate and copy text, code, pictures and files between each of the machines while I am testing. We can handle it through spoke-ego or something."). An idea only: nothing is designed, no card, no number. To settle before it is a card:
  - Which Spoke carries it. Spoke-Ego was named, but it is the Spoke for secrets and credentials (`docs/spoke-ego-handover.md`), not for messages; the chat could ask Ego for the key that proves which machine is which. Not studied.
  - The owner, 22 Dec 2026: "So Garrio also works as a 'messages to self' system". One way: your own machines appear in Garrio as chats with yourself, so the window, the bubbles and the copy icon are the same ones. Not checked against the engine: libpurple has no such service today.
  - How each machine knows the other is the same user (the owner, 22 Dec 2026: "how do you think we will get the credentials that we are the same user on the machines?"). Two ways, neither checked, both acceptable to the owner ("That also works"), nothing chosen: (1) pair once, where one machine shows a short code and you type it on the other, and each keeps the resulting key in Spoke-Ego; (2) trust the machines already on the same Tailscale login, which the Machines panel reads, so no new sign-in. Not checked: how Ego stores a key, and what Tailscale's status says about who owns a peer.
  - Pairing could also offer to copy Garrio's accounts to the other machine (the owner, 22 Dec 2026: "Pairing with another client should also have the option to copy over the accounts?"). An option the user switches on, never automatic. Passwords and keys would travel only through Spoke-Ego. To settle first, not checked: a WhatsApp login belongs to one linked device, so a copied login may clash with the original or need a new link from the phone; and per "Respect existing accounts", a copy must never replace or sign out an account already on the other machine.
  - What it reuses first ("Keep what we have first"): the Machines panel already knows the machines and the Tailscale peers; Garrio is the chat window and libpurple the engine for outside services.
  - Files and pictures need a size limit and a place they land; copying code needs to keep its line breaks.

- Short maker names in the Wi-Fi scanner (the owner, 13 Dec 2026, after 3040A: "in the future, we might want to make an alias table - ie. "ASUSTEK COMPUTER INC." = "Asus", but let us not overcomplicate this further"). Section 3at.

- Code review and move to .NET 10 for Roda's older parts (the owner, 9 Dec 2026, with 2509A): review the older code, and bring every part still on an older .NET (for example the .NET 6 helpers found in the Ianitor PE round of 4 Dec: RodaFind, RodaSearchHost) up to .NET 10. Today all 35 projects in the repository's `src` target net10.0-windows, so first check which parts are meant.

- RetroArch as a second engine in the Games room (the owner, 12 Dec 2026: "I think we can skip retroarch until further notice"): a part fetched on a yes, for the consoles ares lacks (Nintendo DS, PSP, Dreamcast, arcade, DOS, Amiga, C64), with only cores free to use and share (2802A). Licences and the comparison with ares: section 3ao.
- From the emulators (2803A, 12 Dec 2026): fetch the emulators for the newer consoles (Dolphin, PCSX2 and the like) as parts on a yes, where today Roda only starts one the person already has. Licences: section 3ao.
- 930 jump lists: right-click a program on RodaBar for its recent files and its tasks (1624B; mockups first). Source: 1302.
- 931 window previews on hover, with a full-size peek (1623B). Bring Cairo's own preview code (`TaskThumbWindow`, `TaskThumbnail`) back from the parent of `c968d87` (413).
- 1766 sound effects on alerts (action centre).
- From the shell survey (4 Dec): 875 mouse wheel on bar buttons; 876 Show desktop per screen; 880 typo-tolerant matching; 882 App Paths and PATH programs; 884 Explorer's right-click menu on Programs entries; 886 Update and restart, Advanced restart; 893 media keys (now playing came forward with 1989A and 1927A); 895 keep awake; 899 power mode; 904 window grid; 905 saved layouts; 909 RodaBar's words in the language tables; 910 script-driven menu-bar items.
- From PowerToys (4 Dec): 914 unit converter; 916 hold Win for a shortcut card (its 44 shortcut lists, `ShortcutGuide\...\Manifests`); 917 Space for a quick file preview (Peek's preview-handler hosting). MIT sources for Later cards: 892 PowerDisplay (`powerdisplay\PowerDisplay.Lib\Drivers\DDC`, `WMI`); 895 Awake (`awake\Awake\Core\Manager.cs:141-151`); 896 Windows' own clipboard history API (`cmdpal\ext\Microsoft.CmdPal.Ext.ClipboardHistory`); 904 FancyZones' layout maths (`fancyzones\FancyZonesLib\LayoutConfigurator.cpp:107-192`); 905 Workspaces (`Workspaces\WorkspacesLib\WorkspacesData.h`, `WindowArranger.cpp`); 496 LightSwitch's sunset/sunrise switch (`LightSwitch\LightSwitchService\ThemeScheduler.cpp`).
- From the GitHub sweep (4 Dec): 1300 = 494 stayed Later then and is built now, see below (its sources: PearUI `Native/VirtualDesktopApi.cs`, MaximizeToVirtualDesktop's try-then-fall-back `Interop/DesktopManagerAdapter.cs`, WinJump's per-build files; the sources disagree on the interface number for build 26100+, so try it on the VM's build first); 1301 = 893 stays Later (source: MediaFlyout, MIT); 1307 hot corners (PearUI `Shell/HotCorners.cs`). Sources for other Later cards: 884 Files' `ClassicContextMenuBackend.cs` and `ModernContextMenuBackend.cs`; 892 twinkle-tray's DDC/CI code (MIT; its `node-active-window` module is GPL, not taken); 896 PearUI `Core/ClipboardHistory.cs`; 904 Rectangle's layouts (ideas); 910 GyroShell's plug-in loader `PluginManager.cs` (BSD-3).
- Wallpaper tinted in a colour (1852). The stamp of information about the PC came forward with 2002C (section 3p) and is built (section 3s).
- 494 virtual desktops, with an icon for each desktop: the current one in the menu bar, and each program's desktop beside it in the app bar. 1 a circle, 2 a line, 3 to 12 the shape with that many corners, each with its number inside; 20 px; the current desktop filled, the others outlined (1822C-1827A). Windows' own taskbar never shows which desktop you are on. Brought forward by the Machines menu (1782B), which puts each machine on its own desktop. Feature desktops on virtual desktops come with it (1942A). **Built** (found in the code, 11 Dec 2026): `src/Roda.VirtualDesktops` (`DesktopIcon.cs` draws the shapes), `src/Roda.MenuBar/DesktopMenu.cs`, `src/Roda.Common/Settings.VirtualDesktops.cs`.
- With 494: different programs on different desktops, and Roda's own names. The app bar shows the pins kept on every desktop at the top, then the pins of the current desktop, and lists only the programs open on this desktop, with "Show all desktops" at the bottom; pins are per desktop, the same on every screen (1844B-1846A). Every desktop can be named in Roda, so desktops can be sorted as you like; the name is Windows' own desktop name, so Task view shows it too. Virtual machines and remote computers get a Roda name besides their own, which stays untouched and shows on hover. The menu bar shows the current desktop's name beside its icon, with the full name on hover. A machine's desktop starts with the machine's name and closes with it; once renamed in Roda, it keeps the new name (1847C-1849A). **Partly built** (found in the code, 11 Dec 2026): the program panel's "Show all desktops" (`src/Roda.ActionCentre/AppBarPanel.Desktops.cs`) and desktop naming (`SetDesktopName` in `src/Roda.VirtualDesktops/Backends.cs`) are there; the per-desktop pins and the names of virtual machines' desktops were not checked.
- Windows' accent colour as Roda's highlight colour (1882B).
- VNC connections in the Machines menu (1811B), Roda's own VNC session with QEMU and Proxmox (2579A; until then VNC computers open in a viewer already on the PC, section 3aa): needs a VNC library under the MIT or BSD licence, or our own code. Libraries that allow it: MarcusW.VncClient (community fork, MIT) and RemoteViewing (BSD). RemoteViewing is archived on GitHub, last change August 2023 (checked 9 Dec 2026).
- QEMU in the Machines menu (1945A): it runs the .qcow2 images Ianitor supports. Roda never installs it; changed 10 Dec 2026 by 2620C (3ac): a QEMU build of our own may be added through the Spoke Manager. Its consoles: VNC (2579A), and SPICE where its build has it (2580B). **Built** (found in the code, 11 Dec 2026): QEMU is a machine kind in the Machines menu, see 2630A-2641A below.
- Virtual machines on other computers in the Machines menu, with start, stop and state: Proxmox and another PC's Hyper-V first (1946A). Proxmox consoles over VNC (2579A) or SPICE (2580B).
- Our own work on SPICE and QEMU on Windows. Decided 9 Dec 2026 in chat, 2581A and 2582B: start now, with fixes and tests sent upstream. The owner, 9 Dec 2026, on SPICE being unstable on Windows: "if spice is unstable, then that sounds like a task for us", then "and we might very well end up doing something special to qemu as well". The SPICE server and spice-gtk are LGPL-2.1 and QEMU is GPL-2.0, so this is never code inside Roda: fixes sent to the SPICE and QEMU projects, or a Windows build of QEMU with SPICE of our own, in a Spoke of its own. Not in Spoke-Quadrum: a Spoke has one licence, and a GPL part makes the whole Spoke GPL (section 5). Roda and Quadrum start it as a program and talk to it from outside, as for every engine.
  - 2581A, QEMU issue 1426 first: `-display spice-app` cannot work on Windows. QEMU always asks for a Unix socket, and the SPICE server leaves Unix sockets out of its Windows build. We work out a small fix (on Windows, spice-app falls back to TCP on 127.0.0.1), build QEMU on the laptop and test it there; the owner writes and sends the patch. QEMU's SPICE code has no maintainer ("Orphan" in QEMU's MAINTAINERS file), and the issue has had no maintainer reply since January 2023.
  - 2582B, WHPX testing with the same build: the WHPX patches waiting on the qemu-devel list (the CET patch of 8 Dec 2026, the migration series) are tested on the laptop and on the desktop PC, and the owner sends the Tested-by replies. QEMU's stable releases now leave WHPX out, and QEMU does not count WHPX as a security boundary.
  - QEMU's rules for AI help (in QEMU master from 8 Dec 2026): commit messages, cover letters, issue texts and replies to reviewers are written by a human, and no agent posts anything; small LLM-assisted fixes are allowed when disclosed with an `AI-used-for:` line. So the owner writes and sends; Claude reproduces, measures, tests and drafts code he can explain.
  - State found 9 Dec 2026: QEMU 11.1.0 (11 Aug 2026) is 4,162 commits behind master; 11.1.4 (28 Nov 2026) is the latest stable release; 11.2.0 is due 8 or 15 Dec. The MSYS2 and Stefan Weil builds for Windows now build with SPICE (read from their build recipes; the binaries not checked), so "missing from many builds" (2021) no longer holds; the socket fault of 1426 does. SPICE issue 36 (slow) is from 2019 and was closed four days after it was opened.
  - A Windows build of QEMU of our own: decided 10 Dec 2026 (2620C, 2630A), published as a release of Erlbon/qemu and added through the Spoke Manager.
  - Changed 9 Dec 2026: nothing is sent upstream after all. The owner decided not to write the commit messages himself, which QEMU's rules require, so the fixes are carried in our own fork instead (next item).
- QEMU as a virtual machine in Roda (the owner, 10 Dec 2026: "We want to use Qemu in Roda as a VM. For that, we might need to build a better interface"). **Decided 10 Dec 2026 (2630-2642) and built**, see the end of this item. It goes past 1945A: QEMU is not only listed in the Machines menu when it is on the PC, but becomes the engine for Roda's own virtual machines, with Roda's own interface around it: make a machine, start, stop, save, and see and use its screen in a Roda window or room.
  - **What there is now (10 Dec 2026).**
    - In Roda: the Machines menu is built and merged (3l), for Hyper-V machines, WSL, Windows Sandbox and remote computers (`MachineKind` in `src/Roda.Machines/Machine.cs`: HyperV, Wsl, Sandbox, Rdp, Ssh); its actions are not yet tried on a machine. There is no QEMU code in Roda. On paper: QEMU in the menu (1945A), its screen through a VNC viewer (2579A) or a SPICE viewer (2580B) already on the PC, each session in its own Quadrum program (2560A).
    - Our own QEMU: the fork github.com/Erlbon/qemu, branch `roda` (its default branch), public, pushed 9 Dec 2026. It is QEMU master of 8 Dec 2026 (7223ad1c9b, just after 11.2.0-rc3) with 15 patches on top. Ten are Mohamed Mediouni's WHPX patches still waiting on the qemu-devel list: VM save and restore, the APIC on Windows' newer interface, CET off by default. Five are ours: `-display spice-app` works on Windows (QEMU issue 1426: SPICE on 127.0.0.1 on a free port, so several machines can run at once; the one-fixed-port version decided on 9 Dec was only to fit QEMU's ten-line rule for AI-assisted patches), no more TSC-deadline error on every reset with kernel-irqchip=off, no more GLib assertion when spice-app starts the viewer, and saving a machine to a file works on Windows (two fixes; broken there since 2022).
    - Built on the owner's laptop with MSYS2 (UCRT64, gcc 16.2, GLib 2.90.2): x86_64 guests only, with SPICE, WHPX, GTK and SDL, 0 build warnings. Tested there on 9 Dec 2026 under WHPX (Windows' own hypervisor platform) with an Alpine Linux guest: boot, reset, save to a file and restore, a running machine moved between two QEMUs over TCP, snapshots (savevm/loadvm) on a qcow2 disk, and the SPICE viewer started by spice-app. The test logs are outside the repo.
  - **Difficulties.**
    1. WHPX is QEMU's least looked-after accelerator: QEMU's stable releases leave it out, QEMU does not count it as a security boundary, and save and restore are marked experimental. Seen in our tests: moving a running 2-vCPU machine with Hyper-V's own APIC (kernel-irqchip on) hung the guest, 2 runs of 2; with kernel-irqchip=off it worked. Restoring a 2-vCPU machine from a file failed once in 10 runs (Hyper-V rejected a register, "exit code 5"); the cause is not found.
    2. Windows faults in QEMU's main loop: more than 63 waiting handles makes QEMU stop with an error (issue 332, for example many virtio disks or network cards), and a serial port on a named pipe hangs QEMU when nobody reads the pipe (issue 2748). Until we fix them in the fork, Roda talks to QEMU over local TCP sockets, never pipes, and keeps machines under the handle limit.
    3. We carry the fork ourselves: every QEMU release means moving our patches onto it, building and testing again, and nobody upstream reviews our changes. Mediouni's patches may land upstream in another form; ours must then be dropped.
    4. Licence: QEMU is GPL-2.0, so it is never code inside Roda or Spoke-Quadrum (one licence per Spoke, section 5). It stays a program of its own that Roda starts and talks to from outside, through QEMU's machine protocol (QMP: JSON over a local socket) for start, stop, save and state. Its source is published, as the fork already is.
    5. The screen: Roda wants the machine's screen inside its own window or room. VNC with an MIT library inside Roda (MarcusW.VncClient, 2579A) is simple, but carries no sound, clipboard or USB. SPICE has sound, clipboard, USB and resizing, but its client library (spice-gtk) is LGPL C with GTK, so it means the viewer as a separate program, or a SPICE client of our own in C#. QEMU's own GTK or SDL window cannot sit inside a Roda window.
    6. A Windows build to hand out: QEMU from MSYS2 needs its MSYS2 DLLs beside it (bundled by hand in our tests; QEMU's install step wanted Windows' Developer Mode for its links, which needed a local workaround), and the build has to be signed and kept up to date. 1945A said Roda never installs QEMU; 2620C (3ac) changed that: our own build may come through the Spoke Manager.
    7. Guests: Windows guests need the virtio drivers (virtio-win, a separate download) for fast disks and network. 3D graphics inside the guest was not tried. Only x86_64 guests were tested; other CPUs run on QEMU's own emulator (TCG), far slower.
    8. Not tested yet: a Windows guest, the faster file formats for saving (multifd, mapped-ram), any PC other than the laptop, and Windows Home.
  - **Strengths if we finish it.**
    1. Virtual machines on every Windows 11 edition: Windows Hypervisor Platform, which WHPX uses, is an optional feature on Home too, where Hyper-V Manager and VMConnect are missing (to check on a Home VM).
    2. It lives beside Hyper-V, WSL 2 and Windows Sandbox on the same hypervisor, so nothing has to be switched off to use the other.
    3. A machine is a folder: a qcow2 disk, with its snapshots inside, and a small description that Roda keeps, with no registration in Windows. The same disk runs under QEMU on Linux and on Proxmox, and Ianitor's .qcow2 images run as they are (1945A). Probably no administrator rights are needed to run a machine (to check).
    4. Full control from Roda through QMP: save a machine to a file and bring it back, snapshots, move a running machine to another PC (tested over TCP), take a picture of the screen and send keys and mouse moves (QMP's `screendump` and `input-send-event`). The last part is what the AI agent in a machine (1983A) needs, without a remote desktop session.
    5. Other CPUs (Arm, RISC-V) for testing through TCG, slowly, with nothing else installed.
    6. The fixes are ours to make: a Windows bug in QEMU or SPICE (the owner, 9 Dec 2026: "if spice is unstable, then that sounds like a task for us") can be fixed in the fork the same day, without waiting for upstream.
  - **Was to be settled when planned (settled by the decision below):** where the QEMU build lives and what it is called (a GPL repository of its own, a Spoke beside Quadrum, or the fork as it is); whether Roda ships our build or only finds a QEMU already on the PC (1945A; 2620C allows our build through the Spoke Manager); the screen route (VNC first, SPICE, or a client of our own); a "New QEMU machine..." beside 1948B's Hyper-V one; Windows guests and their drivers; how much of saving, snapshots and moving machines is in the first build.
  - **Decided 10 Dec 2026 (cards 2630-2642, first claimed as 2610-2622 and renumbered by adding 20 because of the clash with the desktop button and status panel (3ab); page roda-qemu-machines; now planned, as a QEMU kind in the Machines menu).** The owner's ask that day: "interface for Qemu in Roda/Machines". The first build makes, starts, stops, saves and snapshots QEMU machines and shows their screen. Moving a running machine to another PC, and screen pictures and keys for the AI agent (1983A), come later. No other Windows interface for QEMU was found that saves or snapshots a running machine under WHPX (10 Dec 2026: QtEmu, EmuGUI, Qumi are launchers; upstream QEMU refuses to save under WHPX).
    - 2630A Our build is published as a release of Erlbon/qemu, with its source beside it. The first time a QEMU machine is made, Roda offers "Get Roda's QEMU", shows the size, and downloads it into C:\Roda\QEMU only on a yes. A QEMU already on the PC can be picked instead in Settings; Roda asks any QEMU through QMP what it can do and greys out the rest. This changes 1945A for QEMU.
    - 2631A One folder per machine with everything in it: machine.json (Roda's description), the disk (snapshots inside), the UEFI settings file, saved.state after Save, qemu.log. "Add a machine folder..." brings in a folder from elsewhere.
    - 2642B (in chat) Roda's large files live in a folder at the root of the system drive, C:\Roda (the owner: "the point is that it should be in the root"): C:\Roda\Machines, C:\Roda\QEMU, C:\Roda\Drivers. Roda sets the folder's permissions itself, so other accounts on the PC cannot read a user's machines (a folder made on C:\ otherwise lets every signed-in account read, change and delete it). Settings and logs stay in %LOCALAPPDATA%\Roda and %APPDATA%\Roda (**overridden 12 Dec 2026 by 2770A and 2774B**: the folder is the user's choice, on any drive, and everything goes in it).
    - 2632A Roda talks to a running machine through socket files in its folder (qmp.sock, and vnc.sock when Roda's own screen comes), never network ports and never named pipes; tested with our build on 10 Dec 2026. SPICE cannot use them on Windows and keeps a port on 127.0.0.1, as our fork does. This replaces difficulty 2's "local TCP sockets".
    - 2633A The first build shows QEMU's own window, plus "Open in SPICE viewer" where one is on the PC (2580B). Roda's own VNC window follows as the next build, as Quadrum's first session kind (2560A, 2579A).
    - 2634C The New machine window offers "Modern (UEFI)" (q35, the default) or "Older systems (BIOS)" (pc, boot CD on AHCI, Q4); 4 GB, 2 processors, a 64 GB growing disk to start with.
    - 2635A Save writes the running state to saved.state in the machine's folder and ends QEMU; the next start restores it and deletes the file. A failed restore keeps the file and offers "Start fresh", which asks first.
    - 2636A Snapshots in the machine's submenu: "Take a snapshot..." at the top, then the snapshots newest first, each with "Go back to this one..." (asks first), Rename and "Delete...".
    - 2637A The New machine window (1948B) gets a "Run with" row, shown only when both engines are there; the file picks first: .qcow2, .img, .vmdk, .vdi to QEMU; .vhdx, .vhd to Hyper-V; an .iso to Hyper-V where it is on, else QEMU.
    - 2638C An existing disk stays where it is, with a thin overlay in the machine's folder; the original is only read. "Make it whole" in the machine's Settings copies it in later.
    - 2639A Windows guests on devices Windows knows (disk on AHCI, an Intel network card); a driver CD can be attached in the machine's Settings. Windows 10 and Server, not Windows 11 (no TPM in QEMU's Windows build, checked 10 Dec 2026). The owner's note: download the driver CD once and see which few drivers are actually needed, instead of fetching hundreds of MB (each download after his yes).
    - 2640A The built-in network only (no driver, no administrator rights), with ports passed through per machine in its Settings, or no network.
    - 2641A Before a sign-out or shutdown, Roda saves each running QEMU machine as 2635A does; Windows shows that Roda is saving, and the sign-out can still be forced.
    - Settled by earlier rules, no card: QEMU stays a program of its own (GPL-2.0); the "QEMU" engine tag in the one list (1947A), folders (1951B), Roda names (1847C); click to connect and stop while starting (1931A); Shut down, Save, Turn off (1933A); alerts for what Roda did not do (1936B); VNC as the default screen (2580B); boot CDs on AHCI (Q4); Windows Hypervisor Platform off: the menu says so and offers to switch it on, as 1935A; machines keep running when Roda closes or restarts.
    - **Built** (found in the code, 11 Dec 2026; this bullet is newer than the lines above, which say "there is no QEMU code in Roda" as it was on 10 Dec): cards 2630A-2641A. `src/Roda.Machines` has `Qemu.cs`, `QemuCommandLine.cs`, `QemuConfig.cs`, `QemuInstall.cs`, `QemuProcess.cs`, `QemuSnapshots.cs`, `QmpClient.cs`, `Whpx.cs` and `RodaDrive.cs`; `src/Roda.MenuBar` has `MachinesQemuDialogs.cs`; tests are in `src/Roda.Machines.Tests/QemuTests.cs`; QEMU is a part in `src/Roda.Common/Spokes/spokes.json`. Seen in the code: machine folders (2631A), sockets in the folder (2632A), "Open in SPICE viewer" (2633A), UEFI or BIOS (2634C), Save and "Start fresh" (2635A), snapshots (2636A), "Run with" (2637A), "Make it whole" (2638C), a driver CD (2639A), ports passed through (2640A), saving before a sign-out (2641A). Each card's exact rule was not read line by line.
- A sound device for each feature desktop, so a media desktop can play through the TV's speakers (1971B). Until then, Windows' own setting for each program in the Volume mixer.
- An AI agent working inside a machine (1983A): an agent with computer use works in a virtual machine, Windows Sandbox or WSL, shown on the AI screen through Roda's own remote desktop window, where you can take over at any time. After that window (step 2 of 1942A).
- Tools that act, for Roda's MCP server for users (1982C): open a program, move a window or bring it forward, post an alert. Each is off until it is ticked in Roda's settings.
- A Linux virtual machine's desktop in Roda's own remote desktop window (xrdp on the Linux side), as for WSL (3r, 2101B-2104B). Ask again when the second step of 1810C is planned.
- **Linux programs through WSL** (the owner, 11 Dec 2026: "We hope to run android, obviously. But I would like to run
  Linux programs via wsl too"). Asked for, not yet decided card by card. Single Linux programs as ordinary Roda
  programs, next to the whole Linux desktop of 3r (2101B-2104B). WSLg, WSL's part for windows, shows each Linux window
  as a window of its own on the Windows desktop; WSL and WSLg are Microsoft's, open source (MIT) and supported.
  - **Already there:** the Machines menu lists WSL distributions and opens a terminal in one (3l, `Launchers.cs`).
    The Programs menu reads the Start menu, where WSLg puts the Linux programs it finds, in a folder named after the
    distribution (to check on a PC), and `ProgramFilter` already treats `wslg.exe` as a launcher, so the entries
    should show today. Not seen on a PC yet.
  - **Window bar (the first gap):** WSLg's windows belong to its remote-app client (`msrdc.exe`), so `ProgramNames`
    would name every Linux window after that client, and they would all count as one program. The fix is a case like
    the one for `ApplicationFrameHost.exe`: the Linux program's own name, matched to its Start-menu entry, with the
    distribution's name. Check on a PC first which process and window class WSLg's windows have.
  - **A switch in the Programs menu** (the owner, 11 Dec 2026: "I think we need a switch or a slider from the pc
    program menu to linux"): cards 2730-2735 on the page https://claude.ai/artifact/1gqnkfu9SBkeGJMEZi4qGr (the
    control, its stops, the words, a PC without Linux, where it opens, what search covers). **Answered 11 Dec 2026**
    (the owner: "Roda programs switch: 2730: slider · 2731: windows, linux, android · 2732: windows · linux · android ·
    2733: show the stop, with a set-up offer · 2734: where you left it · 2735: everything, tagged"):
    - **2730A Slider:** a sunken track with the words on it; a raised block slides to the chosen one. Click a word or
      drag the block. At the left of the Programs menu's top row, before the search field.
    - **2731A Three stops, Windows, Linux, Android:** Android apps move out of the Windows list onto a stop of their own.
    - **2732A The words "Windows · Linux · Android":** each stop named after the system its programs are made for.
    - **2733A A PC without Linux shows the stop, with a set-up offer:** what Linux programs are, and one button, "Set
      up Linux programs", which says the download size and any restart, then runs Windows' own installer only on a
      yes (411).
    - **2734A Where you left it:** the menu opens on the stop used last.
    - **2735A Everything, tagged:** search finds programs on every stop; a result from another stop carries a small
      tag, "Linux (Ubuntu)" or "Android".
  - **Where a program runs, said plainly:** a small tag in the Programs menu, "Linux (Ubuntu)", as the Machines menu
    tags each machine with its engine (1947A); Android apps (3ad) get the same kind of tag, so a novice sees where a
    program runs without learning the names.
  - **Machines menu:** each WSL distribution's submenu lists its Linux programs, as well as the terminal.
  - **Make it just work (MSJW):** on a PC with no WSL, the Programs menu's Linux line offers "Set up Linux programs",
    which shows the download size and runs `wsl --install` only on a yes (411); a restart, if Windows asks for one,
    is said before it starts. An older WSL without WSLg is updated the same way.
  - **Android, by contrast:** Microsoft ended Windows Subsystem for Android on 5 March 2025, so there is no Microsoft
    route for Android as there is for Linux; Android stays with Aesop Fenestra (3ad) and QEMU machines. An open route to
    test is Waydroid in WSL (next idea).
  - **The free system (section 5):** on Route A the same Linux programs run without WSL, so the Programs menu entries
    and tags carry over.
- **Android through Waydroid in WSL** (idea to test; the owner, 11 Dec 2026, after asking whether WSABuilds and the WSA
  kernel could serve Android in Roda: "yes, add it to the roadmap"). A real Android for the apps Aesop Fenestra cannot run
  yet, with every part open. Nothing is decided; Aesop Fenestra stays the Android engine Roda offers (3ad).
  - **Why not WSA:** Windows Subsystem for Android was Microsoft's and closed. Its GitHub repository `microsoft/WSA` is
    an issue tracker only; Microsoft published only its kernel (`microsoft/WSA-Linux-Kernel`, GPL, as the GPL asks),
    never the client that made Android windows, the graphics bridge or the setup, and ended WSA on 5 March 2025.
    WSABuilds (MustardChef, AGPL-3.0 for its scripts) repackages Microsoft's closed WSA 2407 (Android 13), with Google's
    Play services in some builds, and its README reports crashes with those builds on Windows 11 since June 2025. Roda
    never fetches or ships either: they are Microsoft's and Google's (`docs/design.md`, what a company owns in law).
  - **The route:** WSL 2 (MIT) with a kernel that has Android's binder switched on (built from Microsoft's WSL 2
    kernel source with the binder and binderfs options; the WSA kernel shows that binder runs in a Hyper-V guest, and
    serves as a reference only, GPL and frozen at 2024); Waydroid (GPL-3.0) in a WSL distribution, as an outside
    engine by the engine rule (section 5); its app windows on the Windows desktop through WSLg, which speaks Wayland as
    Waydroid does.
  - **First checks, on a PC:** (1) the binder kernel builds and WSL boots with it; (2) Waydroid starts in a
    distribution; (3) one app's window shows through WSLg, as a window of its own (Waydroid's multi-window mode);
    (4) graphics: through WSLg's GPU path or only in software, and how fast; (5) sound; (6) the other Linux
    distributions keep working on the custom kernel.
  - **The cost, said plainly (MSJW):** a custom kernel is set for all of WSL (in `.wslconfig`), not for Android alone.
    If it is ever offered, Roda sets it up and takes it away again itself, says first what changes, and asks.
  - **The free system (section 5):** on Route A Waydroid runs on Linux itself, without WSL or a custom kernel, so this
    route carries over.
- **WSA-Next, used if present** (the owner, 11 Dec 2026: "Did we note this? https://github.com/wesmar/wsa-next"; read
  that day, row 54 of `INSPIRATION-VALUE.md`). The fullest Android on Windows today, and the nearest to "as on the
  phone" for apps that need Google: Android 15 built from AOSP, apps as Windows windows with Start menu entries,
  notifications as Windows toasts, .apk files opened by double-click, Google Play (after registering the PC with
  Google once, which it walks the person through), Windows Hello as the fingerprint sensor, Bluetooth.
  - **Why only if present:** its own code (installer, host, device configuration) is MIT, but it runs Microsoft's
    closed WSA 2407 host and vendor image under Microsoft's package identity, and its main release carries Google's
    apps. Part of its Android side (`vendor/wsa`) is not published. So Roda never fetches or ships it (what a company
    owns in law), as with WSABuilds; the person installs it from its own releases.
  - **What Roda would do with it:** find it, list its apps in the Android room beside Aesop Fenestra's (tagged by engine),
    and drive it through its command line (`status`, `apps`, `install-apk`, `launch`, `stop`) for Add APK, App info
    and Remove. Its apps already get Start menu entries, so the Programs menu finds them today.
  - **Against "as on the phone":** apps that check the device still depend on Google's verdict for an uncertified
    device; its README says banking apps may ask to sign in again. To check on a PC.
  - **First checks, on a PC:** install it from its release; do its apps show in the Programs menu and on the window
    bar with their own names and icons; do its commands answer as the README says.
  - **Code to take** (read 11 Dec 2026, `INSPIRATION-VALUE.md`, "WSA-Next's updater and APK reader, read"): for
    `ReleaseFetch`, resuming broken downloads, retries that wait for the network, and a size limit while downloading
    (**built 11 Dec 2026**);
    for Roda's own update, going back to the previous version (**built 11 Dec 2026**); for the Android room, reading an app's name and version
    from the file itself, `.apks`, `.apkm` and `.xapk` included, and the newer / same / older rule. MIT, ported to C#
    with its notice.
  - **Its future depends on Microsoft's host:** it works because WSA 2407's Windows side still runs on Windows 11.
    If a Windows update breaks that, there is no fix from outside.
- **Android on Linux, the other routes** (the owner, 11 Dec 2026: "Are there android on Linux software?", then "yes, add
  them to the roadmap"; the projects are rows 60-66 of `INSPIRATION-VALUE.md`, from Claude's knowledge, licences to
  check). Ideas, not decided:
  - **Android apps without Android:** the Android Translation Layer (ATL, GPL-3.0) does on Linux what Aesop Fenestra does;
    with Aesop Fenestra, the single-app engine for a free Roda (section 5, Route A).
  - **Android in a machine:** BlissOS or Android-x86 as a QEMU machine in the Machines menu, which Roda can run today
    with no new engine; a whole Android screen rather than app windows. The image is fetched only on a yes (411).
  - **Not for Roda:** Anbox (ended 2023), Google's Android Emulator (its Play images are Google's), Genymotion
    (commercial), Redroid (a server container, no app windows).
- **Your phone's apps in Roda** (idea, 11 Dec 2026; scrcpy, Apache-2.0, row 66). The person's own phone, shown and
  used on the PC: its apps, its store, its sign-ins and notifications. Apps that check the device run, because they run on a
  certified phone, but many hide their screen from mirroring, so the PC shows black, and some refuse to start while
  developer options are on (correction, 11 Dec 2026; Roda says so plainly when it happens). The one route that is truly "as on the phone" (`docs/design.md`, section 1). scrcpy is a
  separate program on Linux and Windows; newer versions can show a single app as a window of its own (to check).
  - **The cost:** the phone must have USB or wireless debugging turned on, which is not a novice step. Under MSJW Roda
    would lead the person through it once, with pictures, and remember the phone after that.
  - **First checks:** one app as its own window, sound, typing, how it behaves when the phone locks or leaves the
    network; Microsoft's Phone Link does part of this for some phones and is the thing to compare with.
- Roda on Linux (idea, 6 Dec 2026): Roda as the desktop on Linux too. Today it is built on parts that exist only on Windows: WPF for its windows, and ManagedShell for the taskbar, the tray and the space kept free at the screen edges. A Linux Roda needs a user interface that runs on both systems, such as Avalonia (MIT), and its own Linux side for the bars, the tray and the window list (Wayland's layer-shell, the StatusNotifierItem tray). The parts of Roda with no Windows code in them could be shared. Large. Ask again after the first release. Widened on 11 Dec 2026 into the goal of a free system under Roda (section 5, "A free Roda, the system under it included"), with Linux as one of three routes.
- Screen recording with the screen grabber: an area, a window or a screen saved as a video file (MP4), with the mouse pointer if set (the owner, 7 Dec 2026). Built on Windows' own screen capture (Windows.Graphics.Capture) and Media Foundation; ShareX and OBS are GPL, ideas only.
- Sound recording: the PC's own sound, the microphone or both, saved as a sound file on its own or with a screen recording.
- A SoMe feature desktop (the owner, 7 Dec 2026): a kind of its own (3m, built on the 3n template) for social media and messaging: Facebook, Messenger, Snapchat and WhatsApp. Its state on the bar: unread messages and calls, where the program shows them. "Send to" for pictures, links and files. Ask again when this list is planned.
  **Lower resource use is a goal of this kind, not a side effect** (the owner, 7 Dec 2026: "the electron apps are ram thieves"). Each chat app as its own Electron or WebView2 program carries a whole browser engine of its own. The SoMe desktop should cost clearly less than the same programs side by side, and Roda should show it: measure the four as their own apps, then on the SoMe desktop, and put both numbers on the desktop's resting-pointer readout (1991B). Ways to get there, to be compared when planned:
  1. The sites in Roda's own window, all on Roda's one shared WebView2 engine (1991B, 2275B), instead of one engine per app.
  2. Native clients without a browser engine where they exist. For WhatsApp: ZapFast (Rust, egui, MIT by its listing; built on the whatsapp-rust library), a program on the kind's list like any other (2158C; Roda stays C#). Unofficial WhatsApp clients risk the account being suspended by WhatsApp; Roda must say so where it is offered, and the official client stays the default.
  3. Efficiency mode for the chat windows not in front (1991B), and the layout default "one in front" so only one page draws at a time.
  4. One multi-service program instead of one app per service. Pidgin (C, GTK, GPL; stable 2.14.14 of January 2025, Pidgin 3 only in preview builds) runs on the PC with no server; its libpurple plugins: purple-gowhatsapp (WhatsApp, Windows untested), purple-presage (Signal), purple-discord (Discord, Windows builds; temporary IP bans reported), tdlib-purple (Telegram), purple-facebook (Messenger, no recent state found). Nothing for Instagram, Snapchat or Teams. Or Matrix bridges (mautrix: WhatsApp, Messenger, Instagram DMs, Signal, Telegram, Discord, Slack, Bluesky) with one lean Matrix client such as Robrix (Rust, Makepad); this needs a Matrix server running the bridges (a home server, for example), and encryption ends at that server.
  What the services have (researched 8 Dec 2026): Meta shut down the Messenger desktop app on 15 Dec 2025 (Messenger is the website now), and replaced WhatsApp's native Windows app with a WebView2 wrapper of web.whatsapp.com in Nov 2025 (Windows Latest measured about 300 MB idle at the login screen against 18 MB for the native app, and up to about 1.5 GB in use). Messenger, Facebook, Instagram and Snapchat have no lean native client, so route 1 is their saving. Leaner clients found for the others: Telegram Desktop (official, C++/Qt), Unigram (WinUI, GPL) and Quill (Rust, beta); Copiale (Rust, Signal, lists Windows); Abaddon (C++/GTK, Discord, GPL, Windows releases), Serein (Rust, egui, Discord) and Discord's own announced Rust rewrite; Ebou (Rust, Mastodon, Windows beta). Unofficial WhatsApp and Discord clients risk the account.
  An idea, not decided (the owner, 8 Dec 2026, on Pidgin: "a almost abandoned LGPL project... hmmmmm.. too bad we have no experience in retooling those"): retool Pidgin or libpurple ourselves, as Roda was retooled from Cairo. It would be a separate project and program, never part of Roda's code: libpurple is GPL (a few parts LGPL by some packagers' listings), so for Roda it is ideas only, while a fork of our own stays GPL and Roda only starts it. Ask again when this list is planned.
  Check before planning: maturity, Windows builds and licence of each client and plugin above in its own repository (all were found through listings and READMEs, none installed), and the licence of ZapFast and whatsapp-rust.
- The AI room becomes the **Code room** (first the owner, 8 Dec 2026: "the AI feature is likely to become the Code feature, I think programming tools also fit in under the same umbrella"; named in 2530A, 9 Dec 2026; confirmed by the owner, 11 Dec 2026: "it is not called AI anymore, but Code"). The AI kind (3n, built) widens to programming tools beside the AI programs: editors and IDEs, terminals, git tools, each as a client profile (1985C), with the same three layouts, session states and "Send to". Chat-only AI apps stay (1975B). Which programming tools come ready-made was settled on 25 Dec 2026: 4324A, editors and git programs, no terminals.
- "Add recommended programs" in the Programs menu (the owner, 8 Dec 2026: "we should wrap choco or pinget so we can have a "add recommended programs" to the menu"). Roda would install them through a package manager it wraps, not with installer code of its own: Chocolatey (choco) or Pinget (Devolutions' portable winget, MIT: one exe, no MSIX, the winget community source and its ids). The owner's other projects already do this: the Ianitor builder always uses Pinget, never winget (913B); W11PPI tries Pinget first with winget as backup (1387A, `Deploy\Engine\Software.ps1`), and winget ids are its fallback when a Chocolatey install fails. Study: `findings.md` in `w11ppi-pinget` (27 Nov 2026, outside the repo). It would be the Programs menu's first part that uses the network: the edit mode's uninstalling stays offline (2386C). **Built 10 Dec 2026**, see section 3ae (`src/Roda.Programs`: `ProgramOffer.cs`, `ProgramUpdatesWindow.cs`, `UpdatesAlert.cs`). **16 Dec 2026 (the owner: "I want us to use the exact same menu layout as the start menu, not change to a separate window. That is the whole point in keeping the same categories"):** "Install programs" is no longer a window; the Programs menu turns into the install list in place, in its own columns, boxes and finer headings, a tick box on each row (`src/Roda.MenuBar/ProgramsMenu.Install.cs`).
  Requirement (the owner, 9 Dec 2026): Roda does not only suggest programs, it also keeps installed programs up to date ("a way to keep them updated, which is also important"; "not only suggest programs, but keep installed programs up to date"). That means the programs on the PC that the package manager knows, not only the ones Roda installed. **Built 10 Dec 2026**, see section 3ae. The study made before it was built: UniGetUI (`github.com/Devolutions/UniGetUI`, MIT, C# on .NET 10; maintained by Devolutions since March 2026) can serve as the template, and as code to take where it fits (checked 9 Dec 2026, nothing taken yet). Its package engine is apart from its Avalonia UI, in `src/UniGetUI.PackageEngine.*`: one project per manager (WinGet, Chocolatey, Scoop, PowerShell and others), `Operations` (install, update, uninstall jobs), `PackageLoader` (what is installed and what has updates) and `Serializable` (its bundle format, a candidate for the recommended list). Its WinGet manager calls `Devolutions.Pinget.Core` (NuGet) as a library, so Roda could reference Pinget.Core directly instead of starting an exe. Recommended route: Pinget.Core plus a small layer of Roda's own modelled on UniGetUI's operations and update check, not the whole engine, which pulls in its `UniGetUI.Core.*` projects (settings, logging, language, icons). Leave out `UniGetUI.Interface.Telemetry`. Copied files keep UniGetUI's MIT notice, say where they come from, and go in `THIRD-PARTY-NOTICES.md`. Check before taking code: the licences of the libraries it brings along (SQLitePCLRaw, PhotoSauce.MagicScaler for icons). Watch: v2026.3.6 fixed a winget reinstall-update that could uninstall an app or swap it for another of the same name, so updates must match by id and source, never by name. If this grows too big for Roda, it becomes a Spoke of its own (the owner, 9 Dec 2026: "In worst case, we add it as a spoke"; see the Spokes in section 5).
- Small USB sensor panels that Windows does not see as a monitor (Turing Smart Screen and the like): Roda would draw its page and send it as a picture, with a driver of its own for each model (1973C).
- Roda's own task switcher (the owner, 8 Dec 2026: "need to build a task switcher for Roda later"). RodaBar's Switch button (the windows as big tiles) is off by default until then (setting ShowRodaBarSwitch, Settings > Taskbar). To settle when planned: whether it takes over Alt+Tab, what each tile shows (live preview, icon, title), and whether it spans every screen and virtual desktop.
- Greyscale program icons (the owner, 8 Dec 2026: "option to turn existing app icons greyscale, so they fit into the Roda design"). A setting that shows other programs' icons in grey, so that they match Roda's own monochrome icons. Roda would draw them that way itself; the program files are never changed. To settle when planned: where it applies (the Programs menu, the app bar, RodaBar, the tray, search results, the desktop), whether icons return to colour on hover or for the window in front, and whether a theme can turn it on.
- Built-in RustDesk support (idea, to be discussed; the owner, 9 Dec 2026: "roda could have built-in rustdesk support"). RustDesk is an open remote-control program (Rust, with its own relay and ID server that can be self-hosted). It would join remote desktop (3j) and the Machines menu: RustDesk connections in Roda's list of remote computers, sessions on their own virtual desktop, and incoming RustDesk sessions as action-centre alerts like 1812C. The licence is AGPL-3.0 by its repository (to check), so for Roda it is ideas only: RustDesk runs as its own program that Roda starts and talks to from outside, never code inside Roda (section 5, engines). Likely home: Spoke-Quadrum. Tie to the spyware checks (Ianitor and Roda, 9 Dec 2026): remote-control programs are a common way in, so a RustDesk that Roda set up itself must not be marked as an unknown remote-access tool. Not decided. 2575D (9 Dec 2026): RustDesk is tried beside FreeRDP's shadow server on a Windows Home VM as a way into this PC, and decided after (section 3aa).
- Reaching this PC from a web browser, with nothing installed on the other side (2578A). Sources: Myrtille (Apache-2.0, C#, a gateway on Windows; last change March 2024) and Apache Guacamole (Apache-2.0, a Linux server).
- Game-grade streaming with very low delay (2578A): Sunshine and Moonlight, both GPL-3.0, so only as an engine; it would sit with the Games room (Spoke-Otium).
- Ideas from TailRemote for Quadrum's own host (3031; the owner, 13 Dec 2026: "add b to the roadmap"). TailRemote is AGPL-3.0, so ideas only, written in our own C# (section 5). What its Windows host does, from its README and SKILL.md on 13 Dec 2026, not tried: encoders tried in order, hardware HEVC, then H.264, then Media Foundation's software encoder on a PC with no GPU; screen capture through Desktop Duplication, then Windows Graphics Capture, then GDI; a virtual display from a signed virtual display driver it offers to install, for a PC with no screen attached; an optional helper that lets the viewer unlock the lock screen and answer UAC prompts; Wake-on-LAN relayed through another online computer on the sleeping one's network; and a `status` command with plain `Key: Value` lines. Quadrum's host (OpenUU, MIT) is the place for them.

### Ideas, brainstormed and not decided

Nothing under this heading binds. It is here to be argued with, changed or dropped, and none of it is built without a
decision page first.

- **One rail icon for Sleep, Keep awake and Do not disturb** (the owner, 14 Dec 2026: "the functions sleep / awake (from
  powertoys) / do not disturb should be a part of the same icon shown in the rail"). Today: Do not disturb is a rail
  button of its own (1763) with "Presenting" beside it (3055A); Sleep is in the Power menu, the rail's last item; Keep
  awake is not built (895, its source PowerToys Awake, MIT). To settle before it is a card:
  - Sleep is an action that happens at once; the other two are switches that stay on. In one icon, a slip must not put
    the PC to sleep.
  - The icon has to show at rest which switch is on, or both.
  - Moving Sleep out of Power goes against "power is the last item, system lives there" and the four system signs
    settled on 12 Dec 2026 (Sleep among them, not built). Showing Sleep in both places would not.
  - Whether "Presenting" joins them or stays beside them.

## 5. Platform

- .NET 6 to .NET 10: done on 6 Dec 2026, before the first release (the owner, 6 Dec 2026, replacing 403B's "after the release": the release is late anyway). Roda, RodaFind and RodaSearchHost carry their own .NET 10 runtime.
- First releases (the owner's go, 219A): RodaPE 0.4.532 on 6 Dec 2026 (pre-release, for Ianitor), then Roda 0.4.600,
  0.4.605 and 0.4.610 on 7 Dec 2026 (zip and installer, `RodaSetup-<version>-x64.exe`, with SHA256SUMS), all built on
  the owner's PC. GitHub was to build nothing before a release (6 Dec 2026, commit a473b7e); with the releases out, the
  GitHub build (`.github/workflows/build.yml`, 9 Dec 2026) builds only by hand since 12 Dec 2026 (the owner: "we wanted to
  turn off ALL the auto-builds for Roda", "we build locally"); changes are built and tested on the PC by the hooks in
  `.githooks` before they are pushed. Later releases come from it, run by hand on main (Actions > Build > Run
  workflow), which SignPath Foundation needs before it signs (3x).
- Background engines may carry their own licence (the owner, 8 Dec 2026: "I think all of the features or themes will have a background engine, it is fine if those engines have a seperate license"). Each feature desktop or theme can have an engine behind it, and an engine may be GPL, LGPL or AGPL code (a retooled Pidgin, for example), while Roda itself stays Apache-2.0 and the borrowing rule (GPL code is ideas only inside Roda) is unchanged. What keeps them apart, so the GPL does not reach Roda:
  1. The engine is a program of its own (its own .exe and process), never a DLL or library loaded into Roda.
  2. Roda talks to it only from outside, through a small written-up channel: command line, a pipe or local socket with simple messages, or files (as the AI state command, 1977A, and the sensor helper, 1967B, already do). No shared internal data structures.
  3. Its code lives apart, in a repository of its own (the owner, 8 Dec 2026: "Ok, we will add new repos"), with its own LICENSE file, and Roda's notices name it. Never a project reference from Roda's solution to an engine.
  4. Added through Roda's Spoke Manager (3ac, 2622A; Roda's setup carries Roda alone), or built into the RodaPE stick (2629A), as a separate program, with its source published as its licence asks.
  5. Roda works without it: a missing engine greys out that feature, as a missing program does today (2150B).
- **A free Roda, the system under it included** (the owner, 11 Dec 2026: "I want to make roda free, that includes the os,
  if I have to make it from Linux, bsd or if we can evolve librent"). A goal, not a card: Roda itself is free already
  (Apache 2.0); the aim is a whole desktop with no Microsoft part under it. Nothing below is decided; the route is
  the owner's choice.
  - **Where Roda stands (11 Dec 2026, counted on main):** every project targets `net10.0-windows`. The windows are WPF
    (39 XAML files), the bars stand on ManagedShell (the taskbar's space, the tray, Explorer's settings), and 65 files
    in 16 projects call Windows directly (window events, virtual desktops, the NTFS table for RodaFind, Core Audio for
    the volume). The rules, the settings, the language tables and much of the logic in the tested `*Logic` and `*Rules`
    classes have no Windows code in them and could be shared.
  - **Route A, Linux.** The "Roda on Linux" idea (section 4) made whole: a Linux system with Roda as its desktop. The
    windows move to a toolkit that runs on both, such as Avalonia (MIT); the bars, the tray and the window list get a
    Linux side (Wayland's layer-shell, the StatusNotifierItem tray); Windows programs run through Wine, Android apps
    through Aesop Fenestra (3ad), machines through QEMU, which Roda already drives (PR 91, cards 2630A-2641A). The kernel's GPL does not reach
    Roda, which stays a program of its own (the engine rule above). Best hardware support of the three.
  - **Route B, BSD** (FreeBSD, for example). The same port as Route A, on a base system under a permissive licence, like
    Roda's own. Weaker desktop hardware support than Linux (graphics drivers come by way of Linux's, Wi-Fi lags), and
    fewer people to share the work with.
  - **Route C, evolve LiberNT** (https://github.com/LiberNT/LiberNT). A free NT system: a fork of ReactOS, GPL-3.0,
    started in 2026, aiming at programs and drivers written for Windows 11 24H2, for amd64, arm64 and riscv64. Only
    debug pre-releases so far, and its own test results are not yet checked by others. The pull: Roda could keep its
    Windows code if LiberNT runs .NET 10, WPF and the shell interfaces Roda uses; nobody has tried. Work on LiberNT
    itself would be a GPL-3.0 repository of its own, as the engine rule says for any GPL engine.
  - **What would tell the routes apart, when asked:** a LiberNT machine in Roda's own QEMU machines (PR 91), with Roda's current
    build started in it, shows how far Route C is today; a count of what in Roda is Windows-only, project by project,
    sizes the port for Routes A and B. Neither is planned yet.
- Roda's engines are named Spoke-something (the owner, 8 Dec 2026: "All the Roda engines will be named Spoke-something"): the spokes of Roda's wheel, one repository each, with one licence each (so group only code whose licences fit: a retooled Pidgin makes its whole Spoke GPL). On GitHub by 10 Dec 2026: Spoke-Vigil (private) and Spoke-Capio (public); Spoke-Fanum and Spoke-Indago (public) since 11 Dec 2026. The Spokes (the owner, 8 Dec 2026):
  The first five were renamed on 8 Dec 2026 (the owner: "we need to rename the first spokes I started on, I think"; cards 2400A-2404A on page `roda-spoke-names`, outside the repo):
  - Spoke-Garrio (first Spoke-Interact; 2400A, "I chatter"): social media and messaging (the SoMe desktop). Roda's client of its engine (3110B: Roda starts it or finds the running one, reconnects, greys out what needs it) is built as a library, `Roda.Common/Garrio`, 16 Dec 2026, tested against the real engine's Demo protocol, not run live. **The first SoMe window** (cards 3240A-3247B, answered 16 Dec 2026, built 16 Dec 2026, not run live): one Roda window opened by "SoMe" in the Roda menu's Tools box (there is no Rooms menu in the code), greyed with the reason while the engine is not connected; accounts with their conversations, text messages with send, a strip for a closed history, unread counts in the window, a session-only conversation list; accounts through an Add account dialog from the engine's own protocol list (only the Demo protocol works today); a dropped account shows the engine's words and a Try again button (`enable_account`, built in the engine 16 Dec 2026, tried with the Demo protocol only). Not built: pairing and login screens (the engine sends no `qr` or `prompt`), the history key screens (another thread, cards 3230-3239; `SomeRoomHost.OpenHistoryKeyScreens` is their hook), "Get Garrio..." (built 16 Dec 2026 as "Get Spoke-Garrio..." under the greyed line, cards 3250B-3254, section 3ac "The third slice"; Garrio is a part on the Spokes page, its releases on a public repository of their own with the source beside them). The engine client starts when SoMe is first opened, not with Roda (3B), files, presence, typing, a room on a whole screen (3240B was not chosen). Contract: `docs/garrio-engine-contract.md`.
  - Spoke-Fruor (first Spoke-Consume; 2401A, "I enjoy"): media, video, music and reading (the media desktop; the local player, 2158C).
  - Spoke-Otium (first Spoke-Leisure; 2402B, "leisure"): games (the games desktop). Pairs with Negotium.
  - Spoke-Negotium (first Spoke-Work; 2403B, "business", literally "not leisure"): work programs.
  - Spoke-Struo (first Spoke-Code; 2404A, "I build, I arrange"): the Code room (first the AI desktop), with programming tools, Roda's MCP server for users (1982C) and the AI agent in a machine (1983A). Kept apart from Work.
  - Spoke-Quadrum (the owner, 8 Dec 2026: "I think Spoke-Desktop handles the machines part. Everything happens through a desktop", then "spoke-Quadrum for Desktop"): the Machines menu, virtual machines, containers, WSL, Roda's own remote desktop window, VNC and QEMU later (3l, 3r). Every machine is reached through a desktop. Each remote session runs in its own Quadrum program (2560A, section 3aa).
  - Spoke-Sincere (the owner, 8 Dec 2026: "Spoke-Sincere for hardware"): the hardware desktop's readings and the sensor helper with administrator rights (1967B, 1968A, 1770), carrying LibreHardwareMonitorLib (MPL-2.0); small USB sensor panels later (1973C).
  - Spoke-Fanum: the screen grabber, with screen and sound recording later (the owner, 8 Dec 2026: "Yes, Screen grabber is a spoke"). Named Percipio until 9 Dec 2026, when the owner renamed it (2541, section 6): "Profanum?", then "In front of the shrine", then "We can ditch Pro, and call it Fanum instead". Fanum is Latin for "shrine"; the message still comes across: "we offer up our grabs to the shrine". Percipio clashed with Skillsoft's learning platform, and "Percy" with BrowserStack's screenshot-testing tool. Its own repository since 11 Dec 2026, built into Roda as a submodule (3ai).
  - Spoke-Fingo: creative work, image and video editing (the owner, 8 Dec 2026: "Spoke-Creo ?", then "Spoke-Fingo is fine"). Fingo is Latin for "I shape, I mould"; Creo is PTC's well-known CAD program.
  - Spoke-Indago: search (RodaFind, RodaSearchHost), which the owner has plans for (8 Dec 2026: "in my head it is seeker", then "Spoke-Indago then"; "Seeker" is taken by other Windows search tools and Solana's phone). Indago is Latin for "I track down, I search out". Spoke-Aliquid since 23 Dec 2026 (3aj). Its own repository since 11 Dec 2026, built into Roda as a submodule (3aj).
    Wanted for it (the owner, 9 Dec 2026, no card yet): Alt+Space zooms the search toward the user: it takes the centre of the screen with a dropdown, for the more serious queries (the box in the status panel and menu bar stays for quick ones). "We also need to add a lot of logic to that search field" ("Det skal få kjørt seg"). First piece, decided 2558A: commands start with a space and the verb turns bold (see `docs/action-centre-handover.md`). Check before building: the launcher already answers Alt+Space (the "What is where" card 2012 names it), and Alt+Space is Windows' own window menu; one of them has to give way or the two share the key. Built 11 Dec 2026 (3ak): Roda's search has Alt+Space; the window menu stays on a right-click on a title bar.
    - Search by picture (the owner, 9 Dec 2026: "add the dhash to roda roadmap for the seeker"): find the pictures that look like a given one, wherever they are on the PC's disks, also when they were resized, re-saved in another format or downloaded twice under another name. "Where else do I have this picture?", and near-copies of the same picture side by side. Not decided: where it shows (RodaFind, a right-click item on a picture), and which disks are indexed by default.
      - The fingerprint is a dHash: a 64-bit difference hash of a 9x8 greyscale thumbnail, each bit saying whether a pixel is brighter than its right-hand neighbour; two pictures are the same when at most 8 bits differ (unrelated pictures differ by about 32). Near-blank pictures (greyscale standard deviation under 10) are never matched, since they all hash alike. Exactly as in cbzredactor (`core/credit_pages.py`, `dhash`, `is_plain`, MATCH_DISTANCE 8), so Indago's fingerprints and cbzredactor's comic-cover stamps can be compared. cbzredactor is GPL-3.0: Indago writes its own C# for it (the algorithm is a few lines and widely published), or the owner relicenses that part of his own code.
      - Where the fingerprints are kept: in an index of Indago's own (path, size, change time, picture size, dHash), never inside the files. cbzredactor can keep its stamp in a CBZ's ZIP comment, but JPG, PNG and PDF have no such place, and writing EXIF or XMP would change the files (exact-copy checks and backups would then see them as changed). A file whose size and change time are unchanged is never read again, the role the page's CRC and size play in cbzredactor's stamp.
      - PDFs: the first page, drawn by Windows' own PDF renderer (Windows.Data.Pdf). Not PyMuPDF/MuPDF, which is AGPL.
      - Tried first outside Roda (9 Dec 2026), in a Python prototype on a picture collection: 26,763 pictures fingerprinted in about 5 minutes with 22 processes on the 5900X, none unreadable. 1,043 unsorted research pictures were then searched among 19,563 filed ones and the pairs checked by eye: at 0-3 bits apart every pair was the same picture (also recoloured, re-tinted and watermarked copies), at 4-5 bits about 1 in 6, at 6-8 bits none: printed pages, tables and archive cards share a layout and land within 8 bits of each other. So cbzredactor's 8 is far too loose for a search among thousands of pictures (it works there because a page is compared with a few marked credit pages). Indago starts at 3 bits for "the same picture" and shows 4-5 as "maybe", side by side; to be tried when planned: a 16x16 dHash (256 bits), or a second fingerprint (pHash) and the picture's proportions, to tell look-alike pages apart. The prototype (index, find, buckets) is kept outside the repo.
    - Deduplication and similar-file finding (13 Dec 2026): exact duplicates, similar images/media, empty folders and broken files belong in Spoke-Indago, using `czkawka_cli` (MIT, Rust, Windows and Linux) as an external engine (section 5) rather than writing a new dedup engine.
      the owner, 16 Dec 2026: "use the czkawka for the file searcher"; cards 3290B 3291B 3292A 3293B 3294A 3295B 3296A (page outside the repo). Built 16 Dec 2026, first slice: RodaFind.exe `--duplicates` opens "Find duplicates", with tabs for duplicates, empty folders and broken files (look-alike pictures wait for the search-by-picture decision, 3290B). Roda opens it from "Find duplicates..." in the Roda menu (Tools) and from a "Find duplicates on X:" button in "Free up space" (3293B), in the user's own folders, or in those on that drive (3296A). czkawka is never given its delete switch: Indago moves what is ticked to the Recycle Bin itself and leaves a file on a drive without one, with the reason (3294A); every copy but the oldest starts ticked, and a group with every copy ticked keeps its oldest (3295B). czkawka_cli is the Spoke Manager part "czkawka", fetched at once when missing (3291B), from releases of ours at `Erlbon/czkawka` (czkawka's own release has no SHA256SUMS, which the manager requires, 2319A). `Erlbon/czkawka` was made on 16 Dec 2026 (the owner's yes): czkawka's own licence file and release 12.0.2 with `czkawka_cli-12.0.2-win-x64.zip` (czkawka's exe, unchanged, checked against GitHub's fingerprint of qarmin's file, with LICENSE_MIT) and SHA256SUMS.txt, and a one-paragraph README in the owner's approved words (16 Dec 2026). Tried the same day with the real czkawka_cli 12.0.2 on a test folder: all three finders' JSON reads as expected, the window shows the group with the oldest copy unticked, and Indago's RecycleBin moved a real file to the Recycle Bin. czkawka writes paths in lower case, so the window shows folder names in lower case. Not tried: Roda fetching the part through the Spoke Manager, which needs a Roda release carrying the new list.
  - Spoke-Vigil: the PC's watchman, shared by Roda and Ianitor (the owner, 9 Dec 2026: "Is this heading into Spoke-Vigil country?", then A). Not only spyware (the owner: "Vigil is a lot more than spyware, though. virus, overheating, low storage space etc...."): it watches for whatever is wrong with the PC and says so in plain words. First the spyware checks of section 3w: the list of monitoring programs (2500A), "Ways into this PC" (2501B), the root-certificate check (2502A) and the live watcher (2503C). Then viruses, overheating, low storage space and the like. Ianitor's product is an executable of Vigil that Ianitor calls (the owner: "the product for Ianitor has to be an executable of vigil, which can be called"); it checks a switched-off Windows offline, while Roda uses Vigil live. Ianitor's Startup doctor becomes its offline mode. Self-contained .NET runs in the Ianitor PE, as Roda does, so the executable can be C#. Decided 9 Dec 2026 (cards 2506-2515, section 3x). Vigil is Latin for "watchman", beside Ianitor, "doorkeeper". Name checked: no active trademark for the bare word VIGIL; see section 3x.
  - Spoke-Ego: the identity store and approvals (3z; the owner, 9 Dec 2026: "Spoke-Ego if you need a codename", then "or is
    that superego?"). Ego is Latin for "I": the identity. Freud's superego, the conscience that approves, fits the
    approval side, but the word is a modern translation of his German "Über-Ich", not Latin like the other Spokes' names.
  - A Spoke for programs, if need be (the owner, 9 Dec 2026: "In worst case, we add it as a spoke"): "Add recommended programs" and keeping installed programs up to date (section 4) start in Roda, and move to a Spoke of their own if they outgrow it, for example if the package code grows large or installs need a helper with administrator rights. Not for licence reasons: UniGetUI is MIT, which fits Roda's Apache 2.0 as long as its notice is kept. This Spoke exists since 10 Dec 2026: Spoke-Capio (Erlbon/Spoke-Capio, public, Apache 2.0, no release yet), the programs engine for Roda and W11PPI through Pinget, winget and Chocolatey; its design is in that repository's docs/DESIGN.md. It installs other people's programs; Roda's own parts come through the Spoke Manager (3ac). Roda's screens for it are built (3ae).
  Stays in Roda (the owner, 8 Dec 2026, "I think you are right"): the Web page desktop with Roda's one shared web engine, which several desktops use.

## 6. Names (9 Dec 2026, cards 2530-2545)

A review of the names of Roda's parts: correct, easy to understand, not used for something else (the owner, 9 Dec 2026: "we need a critical analysis of the different named parts of Roda ... I am especially thinking about the feature desktop", then "also the \"action centre\" is probably misnamed"). Decision page: https://claude.ai/artifact/TDwpNkV9g6rHvdWW2XwA6d. The page first showed these cards as 2510-2525; Spoke-Vigil had taken 2506-2515 (3x) in the meantime, so they were renumbered by adding 20, and the owner's answers are recorded under the new numbers.

Older sections keep the old words as they were decided; the new names below apply from now on, in the roadmap and in what people see. Code names (FeatureDesktop, ActionCentre, RodaBar, AppBar) stay until a quiet moment (2533A).

| Card | What | Size | Note |
|---|---|---|---|
| 2530A | The feature desktop is now a **room**: the Media room, the Machine room, the Hardware room, the Web page room, the Code room (first the AI room; Code from 11 Dec 2026), the Games room, the SoMe room; "Make this screen a room...". A room is one place for one kind of tool, on a whole screen, a virtual desktop or in a window | - | Xerox PARC's Rooms (1980s) was the first desktop given to one task. **Built** (11 Dec 2026, the renaming): what people see says room: the "Rooms" settings page, "Make this screen a room...", "Stop using this screen as a room", the rooms' notes. The Code name came with the posters PR; the SoMe room and the Code room's tools have rows of their own |
| 2531A | A room in a window works in two ways, by what is inside. Rooms Roda draws itself (Web page, Hardware, a machine through Roda's own remote desktop window) open as one real Roda window. Rooms of other programs (Media, AI, Games, SoMe) get a frame: a window-sized area Roda keeps, where the layouts place and guard the programs' own windows; moving or resizing the frame moves them. 2159A holds: Roda never takes another program's window into a frame of its own | medium | - |
| 2532A | A PC with one screen gets the room in a window first, and a room on a virtual desktop when 494 comes (1972A now gives both) | - | Changes 1972A |
| 2533A | The words around it follow: room bar (was feature bar), room wallpaper, a "Rooms" page in Roda's settings, "kinds of room" in the roadmap. Code names stay until a quiet moment | small | **Built** (11 Dec 2026, the renaming): the "Rooms" page and the room words in the menus; the room bar and room wallpaper show no name of their own. Code names stay |
| 2534A | The action centre is now the **status panel**: the menu bar's right side made large (1924A). Windows 11 dropped the name Action Center, and the panel holds mostly state, timers, the calendar and the account, not actions | small | **Built** (11 Dec 2026, the renaming): "Status panel" on the menu bar settings page, its key and tick, the timers' and clock texts, "Move to the status panel", What is where; all languages |
| 2535A | The app bar is now the **program panel**: pinned and open programs on the left, the mirror of the status panel. "Appbar" is Windows' API word for any docked bar, and Roda says "programs" everywhere else | small | **Built** (11 Dec 2026, the renaming): "Program panel" in Taskbar settings, "Keep the program panel open", "Pin to" and "Unpin from the program panel", What is where, the Welcome page; all languages |
| 2536A | RodaBar is now the **window bar**: open windows at the bottom; menu bar at the top, window bar at the bottom | small | **Built** (11 Dec 2026, the renaming): "the window bar" on the Taskbar settings page's lines and in What is where; all languages |
| 2537B | The info stamp keeps its name, one spelling everywhere: "info stamp" (the owner: "desktop info is too generic and used by other programs. info stamp is rather unique"). The "Information stamp" section on the Desktop settings page becomes "Info stamp" | small | **Built** (11 Dec 2026, the renaming): the Desktop page's section is headed "Info stamp" |
| 2538A | Roda's own settings window is always "Roda settings", with the wheel icon; the Settings menu (3u) keeps its name | small | **Part built** (11 Dec 2026, the renaming): "Roda settings" in the window title, the Roda menu and the texts that name it (sv, de and nl too). The wheel icon on the window was not checked |
| 2539A | Developer tools are now the **developer channel** (as 1977A already says), apart from browsers' F12 developer tools | small | **Built** (11 Dec 2026, the renaming): "Developer channel" on the Advanced page, and in the control channel's and the dev tools' messages |
| 2540B | Spoke names show in Roda and carry over to separate programs (the owner: "We want to offer seperate programs based on most of the spokes. That means the names need to carry over"). Each Spoke name is a product name, so each gets a name check before its first release | - | - |
| 2541 | The screen grabber's Spoke is renamed from Percipio to **Fanum** (the owner, 9 Dec 2026: "Profanum?", then "In front of the shrine", then "We can ditch Pro, and call it Fanum instead"): fanum is Latin for "shrine", and "we offer up our grabs to the shrine". This also ends the clash with Skillsoft's Percipio, which 2540B made a product-name clash | - | - |
| 2542A | Sincere keeps its name | - | - |
| 2543A | Vigil keeps its name | - | - |
| 2544A | Fingo keeps its name | - | - |
| 2545 | The edge strips are now **borderlines**: the 10 px lines kept free at a screen's edge, from which the status panel and the program panel open (the owner, 9 Dec 2026: "I said borderlines") | small | - |
| 2596A | The program panel becomes a **launcher only**, like Android's app drawer: pinned favourites at the top, all programs A to Z with a search box, and folders. Open programs leave it; they are shown by the window bar only (the owner, 10 Dec 2026: "I am thinking the left program bar will be an app bar instead, since the bottom bar does the same work"; B, a launcher with a short strip of open programs, was not chosen). Its model and rules may be ported from AOSP's Launcher3 (INSPIRATION.md, "Android's own panels") | large | Changes 2535A. Its name: 2597 |
| 2597 | The launcher keeps the name **program panel** (Keep as is, the owner, 10 Dec 2026). It still holds programs and mirrors the status panel; "launcher" (A) and "app bar" (B) were not chosen | - | **Built** (11 Dec 2026, the renaming): see 2535A |
