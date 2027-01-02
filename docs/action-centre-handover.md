# Action centre: build handover (5 Dec 2026)

For whoever continues the build, on another machine or in a fresh session. Read this first, then
`docs/action-centre-design.md` (the owner's decisions in his own words, cards 1760-1780), `docs/ROADMAP.md` section 3f
(build status line) and `docs/action-centre-survey.md` (ideas from other shells; GPL/AGPL/LGPL code is never copied,
ideas only; dunst is BSD-3 and may be ported with a notice).
Pages and notes named by a folder alone (for example "page roda-desktops") are local scratch folders, kept outside the
repo, which is public.

Branch `claude/action-centre-ab5678`, three commits on top of `e855909`:

| Commit | What |
|---|---|
| `7fb2dcf` | Slice 1: panel, strips, do not disturb, alert store with urgency and history |
| `3735d6b` | Slice 2: disk, CPU temperature and Windows Update alerts; power strip |
| `90add48` | Slice 3: the five items move between the menu bar and the panel |

## What exists

Project `src/Roda.ActionCentre` (WPF library) with tests in `src/Roda.ActionCentre.Tests` (51 tests).

- **Alerts:** `Alert`, `AlertCenter` (active list, history, expiry, replace-by-key, do-not-disturb state), `DndPolicy`
  (the urgency rules), `AlertRules` (disk, CPU, Windows Update thresholds and colours), `LevelTracker` (posts only when
  a level changes), `AlertSources` + `Readers` (disk on fixed drives, thermal zone through WMI, Windows Update Agent).
- **Panel:** `PanelWindow` (strip of Roda's items, strip of Windows tools, do-not-disturb switch, alert list, History,
  power strip), `ToastWindow` (urgent alert over a fullscreen app), `EdgeTrigger` (open at the right edge, close when
  the pointer leaves, pin), `ActionCentreHost` (runs it all; `ActionCentreHost.Instance`).
- **Moving items:** `Placements` (saved as text, e.g. `WiFi=MenuBar;Battery=MenuBar`; empty = all in the panel),
  `BarObjectUi` (right-click menu, drag, drop targets, dimmed stand-ins).
- **Wiring in Roda:** `MenuBarExtensionsShellExtension` starts and stops the host (`#if !RODAPE`) and follows the
  "Action Center" tick (`EnableMenuExtraActionCenter`). `ActionCentreSettingsAdapter` keeps the pin, the do-not-disturb
  switch and the places in the settings file (`ActionCentrePinned`, `ActionCentrePinnedClosed`, `ActionCentreDoNotDisturb`,
  `ActionCentrePlacements`). `BarObjects`, `PlacedMenuBarExtension`, `VolumePanelItem` (+ `AudioEndpoint`, Core Audio
  interop), `BatteryItem`. `NetworkMenuBarExtension` and `VolumeMenuBarExtension` follow the place when the panel is on.
  The menu bar window accepts drops; `SettingsUI` has a "where each item sits" group.
- RodaPE is unchanged: no action centre there (decision 1530A).

## Not verified: do this first

Only a preview rig was used (a small test program that shows the panel with Roda's theme brushes). Not tried in the
running Roda:

1. Dragging an item from the panel onto the menu bar, and from the menu bar to the panel (the panel should open at the
   right edge during the drag).
2. The right-click menu ("Move to the menu bar" / "Move to the action centre") on panel items and menu-bar items.
3. The Wi-Fi item (the existing network menu) working inside the panel: its flyout opening from a window that never
   takes focus. This is the most likely thing to need fixing.
4. The volume popup (slider, mute) from inside the panel.
5. The settings list, and the edge trigger with the real pointer.
6. The power strip buttons (they call Roda's existing Sleep, LogOff, Restart, ShutDown commands and dialogs).

Expect: on first run the network icon leaves the menu bar until it is moved back (all five start in the panel, 1775).

## Not built

- **Slice 4, Windows notifications (1764, 1305): built 16 Dec 2026 (cards 3270A-3277B, see ROADMAP); tried on the
  Windows 11 VM `win11-test` on 17 Dec 2026, with two items open.** On the laptop an unpackaged program was allowed to
  read toasts, `NotificationChanged` threw a COMException, and reading the list every 2 seconds worked. On the VM
  (Win 11 25H2 LTSC, Roda as the shell) these worked: toasts reach the panel, access reads "Allowed" in Settings,
  dismissing in Roda removes the toast from Windows' list and clearing in Windows removes it from the panel (3270A),
  toasts already listed after a restart come back (3275A), the Open button starts the app (3276B), the leave-out and
  urgent lists (3273A, 3272B), and the hide-banners box writes `ShowBanner=0` and switching it off removes every value
  it wrote. **Settled 23 Dec 2026 on the same VM (Roda 0.4.1647, main at ef5edfa9): (1) the hide-banners box (3271C) works.**
  Toasts were sent as PowerShell (a path-style id), as an id with a registry entry and as an id with none, with the box off,
  on and off again; the corner of the screen was checked from inside the VM and photographed. Box off: Windows shows a banner
  for the first two. Box on: neither shows one, Roda has written `ShowBanner=0` under the id's key and noted it in
  `toast-banners.json`, and the toasts still reach Windows' list and the panel. A path-style id such as PowerShell's becomes
  nested subkeys there, and that is right: Windows keeps its own values for PowerShell in that nested key, and the banner
  went away with `ShowBanner=0` written into it. Box off again: both banners are back, the values Roda added are gone and
  `toast-banners.json` is `{}`. Limits found: Roda hides an app only once it has seen a toast from it in Windows' list, so
  an app's very first banner still shows (a new registered id, box on: banner for the first toast, none for the second).
  An id Windows has no app for gets no banner from Windows at all, box on or off, so there is nothing to hide; Roda leaves
  it alone (PR 593) and its message shows in the panel. Why no banner showed on 17 Dec is not known: that day's test
  toast script sent as PowerShell's id, which does show a banner here with the box off (the 17 Dec toast used the older
  ToastText02 layout, the 23 Dec ones ToastGeneric; not compared).
  Not tried: a packaged (Store) app. **Still open:** (2) The refusal alert, which needs
  Windows' notification access switched off. The owner runs the VM; do not touch RodaPE
  images, and never move the laptop's running Hyper-V machines (the only Hyper-V rule: other Hyper-V and admin work
  is fine).
- A real CPU temperature: Windows only gives a plain program the ACPI thermal zone (28 C on the owner's laptop, probably
  not the CPU package). A true reading needs a hardware driver (LibreHardwareMonitor, admin). Decided: leave it for later.
- Screen sharing detection (do-not-disturb treats it like fullscreen, but nothing detects it; urgent alerts during
  screen sharing were never confirmed by the owner).
- History kept across restarts (it is in memory only).
- A settings page for the per-alert "may toast over a fullscreen app" rule (fixed in code: on for disk red and CPU red,
  off for the rest) and for the thresholds.
- Sound effects: Later (1766).
- Panel and menu texts are English only, not in the language tables.
- Bluetooth (891) and brightness (892) do not exist yet; they show as dimmed stand-ins that move like the others.

## Defaults chosen without asking (confirm with the owner)

- Disk checks fixed drives only, not USB sticks (card 1769 said "all drives").
- Urgent alerts toast over fullscreen only where the alert's own rule allows it (disk red, CPU red).
- Windows Update shows one alert at a time: failed (red) beats restart needed (blue) beats updates waiting (yellow).
- CPU: 85 C itself counts as red (his words left it open).

## Decisions after this handover (6 Dec 2026)

Answered on decision pages; never ask these again.

- 1781A Accipio talks to Roda over a JSON channel in Accipio. 1782B Hyper-V and WSL first (1791 VirtualBox and 1792
  VMware on the roadmap, Later). 1783 ship x64 and x86; ARM64 dropped. (Corrected 6 Dec: RodaPE is
  x64 only. Ianitor builds 64-bit Windows PE, which cannot run 32-bit programs; the old "RodaPE needs x86" was wrong.)
  **Replaced 6 Dec by the owner in chat: "drop x86 and arm64".** Roda is 64-bit only, the plain build included; the x86
  and ARM64 platforms, publish profiles and installer scripts are gone. Also his: "I don't think github should be
  building anything of Roda before we release a build": the GitHub build, WinGet and Dependabot files are removed and
  GitHub Actions stays switched off for the repo. Build and test locally. 1790A Accipio and Roda stay
  separate programs. 1793A roadmap wording approved.
- 1784C the disk alert watches fixed drives and USB disks, not network drives (replaces the "fixed only" default above).
- 1785B every red alert may toast over a fullscreen program (replaces the disk-red/CPU-red-only default above).
- 1786A one Windows Update alert: failed beats restart needed beats waiting. 1787A 85 C counts as red.
- 1788A commit, no push. 1789C test the 64-bit build only.
- 1794C one look for the menu bar, the action centre and RodaBar: solid navy with the thin line on the inner edge.
  the owner: "keep a see-through theme in mind for all three later", so all three take their colours from the same
  theme keys.
- 1795A a 10 px reserved strip (programs kept out, like the RodaBar's space) at the right edge; the strip is where the
  panel opens.
- 1796A a pinned panel reserves its width; maximised windows end at the panel and grow back when it is unpinned.
- 1797A an action centre on every screen with a free right edge (no screen beyond it); it opens on the screen the
  pointer is on, one panel at a time.
- 1798A the app bar (the left dock from 1621B) is a mirror of the action centre: hidden until the pointer rests at
  the left edge, then a panel with pinned and open programs, icon and name on each line; same pin, strip and colours.
- 1799A where a screen's left edge meets another screen, the app bar opens from a 10 px reserved strip on that side.
- 1800A first build: pinned and open programs only; Muelle's groups and window previews go on the roadmap.
- 1801B try roll in and roll out live once 1794-1797 are built, in one session (ask before starting Roda).
- 1802A merge main into this branch; this branch's roadmap section became 3h.

Idea from the owner (6 Dec 2026), for the next decision page: Roda signs in as another user on the same machine, in
another window or on another virtual desktop. Windows 10/11 (not multi-session editions) allows one interactive user
at a time, so the options are programs run as the other user in this session, a Hyper-V VM signed in as them (near
1782B), or Windows Sandbox.

Idea from the owner (6 Dec 2026), for the next decision page: remote desktop (RDP, VNC and similar) built into the shell,
"more and more a prerequisite for work". Questions to put: how deep (a list of saved connections that opens the
Windows client, or sessions shown inside Roda's own windows through the Windows RDP control); which protocols in the
first build (RDP only, or VNC too: many VNC clients are GPL, so only an MIT/BSD library or our own code); outgoing only,
or also letting others in; where it lives (menu, app bar, action centre). It meets the sign-in idea above: a session
in a VM or on another machine can be shown the same way.

Idea from the owner (6 Dec 2026), for the next decision page: each virtual desktop gets an icon whose shape has as many
edges or corners as the desktop's number: 1 a point, 2 a line, 3 a triangle, 4 a square, 5 a pentagon, 6 a hexagon;
"after 6, you need to be creative". Roda has no virtual-desktop code yet (494 is Later; 1782B puts each VM on its own
desktop). Open points for the page: what 7 and up look like, since a heptagon and an octagon look alike at 16 px (one
idea: stars, which keep the count of points: 7 a seven-pointed star, 8 two crossed squares, 9 three triangles, 10 two
pentagons, 12 two hexagons; neutral alternatives: the polygon with a small number inside, or that many dots on a ring);
where the icons show (menu bar, app bar, Alt+Tab, the desktop switcher); and drawn mockups at real size before anything
is built. The owner flagged (not ruled out; "the logic is sound") that some stars carry religious or political meaning,
for example two crossed squares; the page should show this beside the mockups so he can weigh it.

Answers of 6 Dec 2026 on the virtual-desktop icons (page roda-desktops; real-size drawings in its
index.html and numbers.html):
- 1822C the current desktop's icon filled, the others as outlines.
- 1823B past 6, the polygon with its number inside (stars, dots and plain polygons cannot be told apart at 16 px from
  about 9 up). The owner: "the first six should also have a number then, to make it same across the board. But are they
  visible at low resolutions?" Drawn at real size: not at 16 px (digits 2-3 px tall, the 3 in the triangle nearly
  gone); readable at 20 px from 4 to 12, the 3 just about. So every icon, 1 to 12, carries its number.
- 1826A desktop icons are 20 px in the menu bar and the app bar (the app bar's lines grow from 16 to 24 px); the menu
  bar stays 29 px.
- 1827A 1 is a small circle with the 1 inside, 2 a line with the 2 above it; 3-12 the polygon with its number inside.
- 1824B icons in the menu bar (the current desktop; click for the list) and in the app bar beside each open program.
- 1825A built with the virtual-desktop work (494), which the Machines menu (1782B) brings forward; Windows' desktop
  interface changes between builds, so test it on the VM's build first.

Answers of 6 Dec 2026 on programs per desktop and names (page roda-desktop-apps), with the owner's words:
- The owner's intention, above all the cards: "Roda needs to be able to rename all desktops on its own, so we can
  categorize them as we want to. Even if the remote machine or vm desktop has an internal name, we want a Roda name as
  well." So every desktop, a machine's desktop included, has a name you set in Roda, and every machine has a Roda name
  besides its internal one (the Hyper-V or WSL name, the remote computer's address), which is left alone and shown on
  hover.
- 1844B pins on every desktop at the top, then the pins of this desktop under its name; right-click a pin: "On every
  desktop" or "Only on <desktop>".
- 1845B the app bar lists only the programs on this desktop, with "Show all desktops" at the bottom.
- 1846A pins per desktop only; every screen's app bar shows the same pins.
- 1847C a desktop's name is Windows' own desktop name, set from Roda (so Task view shows the same); a virtual machine
  gets a Roda name of its own, its Hyper-V name untouched; remote connections are named in Roda's list.
- 1848A+B (the owner: "A and B - why is that not a seperate option?") the name beside the icon in the menu bar, cut short
  when long, the full name on hover, and in the list of desktops.
- 1849A a machine's desktop starts with the machine's Roda name and closes with the machine; read with the intention
  above: it can be renamed in Roda like any desktop, and once renamed it keeps that name instead of following the
  machine's.

Answers of 6 Dec 2026 on wallpaper and signing in (page roda-wallpaper-logon), with the owner's notes in
his words. Found in the code first: beside Explorer, Roda draws no wallpaper (Explorer does); as the shell, Roda draws
one picture over the rectangle around all screens (Cairo's TODO "multiple monitor backgrounds"), reads only the one
Windows `Wallpaper` value, and offers no solid colour; desktop icons sit on the main screen only; Windows' virtual
desktops live in Explorer, so as the shell there are almost certainly none (VM test to confirm). The sign-in page,
lock screen and Ctrl+Alt+Del are Windows' own (Winlogon, LogonUI); Roda starts after sign-in.
- 1850B Roda's own wallpaper page, the same in both modes: beside Explorer Roda hands the choice to Windows, as the
  shell it draws it; changes made in Windows Settings are read back (one set of choices).
- 1851C same picture on every screen (each fitted), a picture per screen picked on a drawing of the screens, or span.
- 1852A a desktop may have its own wallpaper with 1851's choices; none = the main wallpaper; beside Explorer Windows'
  limit applies (one picture per desktop). The owner: "I think we should offer colour tinting and desktop stamping with
  information, like the w11ppi tool does (which I want to integrate in Roda, probably together with LHW)." (w11ppi is
  the W11PPI repo: its wallpaper rotator and the info panel on the wallpaper. Note: w11ppi is GPL-3.0; the owner is its
  only author, so only he can put its code into Roda under Apache 2.0, and only parts that are his own. "LHW" not yet
  confirmed; probably LibreHardwareMonitor, the hardware-sensor library named above for CPU temperature.)
- 1853A a slideshow from a folder (interval, order or shuffle, a different picture per screen); beside Explorer handed
  to Windows' slideshow.
- 1854A "Solid colour" as a choice with a colour picker; the colour also fills the edges of Fit and Centre.
- 1855C (A and B) icons stay on the main screen, the desktop overlay opens on the screen the pointer is on (A), and each other
  screen can show a folder of its own or nothing (B).
- 1856B (not for now; after the wallpaper work) the wallpaper page also sets this user's lock-screen picture, plus a
  "Sign-in look" group for the whole PC (administrator rights): the picture behind the sign-in page, blur off, the
  accent colour. Never a credential provider; never patching Windows' sign-in files.
- 1857A RodaPE gets the per-screen drawing only: Ianitor's picture fitted on every screen; no wallpaper settings there.
- 1858 Keep as is: each user makes Roda their own shell; never for every user.
- 1859A "Start Explorer for this session" in Roda's system menu (the setting stays), and the uninstaller resets every
  user on the PC whose shell is Roda. The menu line is built (25 Dec 2026), and so is the uninstaller (26 Dec 2026).
- 1860C after the first sign-in as the shell, a "Keep Roda as your shell?" box: no answer within 60 s and Explorer
  starts now and is the shell again from the next sign-in; plus a lasting action-centre alert saying how to get back.
  Built 25 Dec 2026 (`KeepRodaQuestion.cs`, `LogonShell.cs`, `Watchdog.AskToKeepRoda`).
- 1861B Roda also starts Store apps' start-up tasks (honouring the switches in Settings and Task Manager) and runs
  Active Setup at sign-in as Explorer would. The owner: "We want to look VERY closely on Active Setup. I think it contains
  all the things we have written in the Roda readme that we do not want." That list is on Roda's web page
  (erlbon.github.io/roda: "What it deliberately does not do" and the "Not wanted" rows: ads, suggested apps, web
  results and Copilot in search, news, weather and widgets, an account to sign in to, telemetry), not in README.md.
  So: survey what Active Setup would run on the VM, checked against that list, before Roda runs any of it.
- 1862C as the shell, virtual desktops only beside Explorer first (machines open as windows on the one desktop, the
  desktop icons hidden); Roda's own desktops for shell mode later, using the safety journal (1308).
- 1863B a short first VM round on the logon basics: switch on, sign in, Shift, the watchdog and the ways back; start-up
  programs, Store apps' tasks and Active Setup; wallpaper on each screen; whether virtual desktops exist; whether
  Windows Settings' Personalisation and Lock screen pages work; sign out, restart, shut down. Then the long list.
- 1865A (page roda-3k) the roadmap gets section 3k (1850-1864) exactly as shown on the page; the Later
  line "492 wallpaper and icons across screens" goes, and a Later line for the wallpaper tint and information stamp
  (1852) comes in.
- Rename Cairo Desktop to Roda (6 Dec 2026; B = everything people see and the code; page roda-rename,
  answered one by one in chat): 1866A the source folder is `src`, with `src\Roda.sln` and `src\Roda\Roda.csproj`.
  1867A the nine CairoDesktop.* projects are Roda.AppGrabber, Roda.Application, Roda.Common, Roda.DynamicDesktop,
  Roda.Infrastructure, Roda.Interop, Roda.MenuBar, Roda.MenuBarExtensions, Roda.Taskbar; the main namespace is `Roda`.
  1868A the default theme is `Themes\Default.xaml`; a saved theme "Cairo" becomes "Default". 1869A settings.json names
  without a product name (MenuHotKey, EnableMenuHotKey, BackgroundImagePath, BackgroundImageStyle, "imageWallpaper");
  the old names are still read (old files, Ianitor sticks) and never written. 1870B Roda's icon on the Welcome and App
  Grabber windows, the wheel alone in the message boxes' grey (art\Make-RodaMark.ps1 draws them). 1871A Cairo's two
  wallpapers and its logo art deleted. 1872A Roda for Cairo in the other languages; their own copyright lines (17)
  removed, so all show the English credit line.
- 1864A (after the VM test) a navy start-up screen with Roda's name and a progress line from Roda's start until the
  bars and desktop are ready, as the shell only. Never a lock or sign-in screen of Roda's own.

Live test (1801B, 6 Dec 2026, 64-bit): the strip on all three free right edges, roll in and out, a 0.1 s brush that
does not open it, the pin reserving 380 px (a maximised Notepad shrank to the panel and grew back), and the panel
following the pointer to the screen above and the small screen: all work. Found and fixed without a card: a window's
title-bar pin floated over the open panel (pins now hide under windows with the "Roda.CoversTitleBarPins" property:
the panel and toasts). Added on the owner's word: "Roda.exe /quit" (QuitSignal.cs), because killing Roda left Explorer's
taskbars on auto-hide (restored by hand to his saved "always show").

Answers of 6 Dec 2026 (page roda-devtools):
- 1803A the menu bar becomes 29 px tall (was Cairo's 23), icons and text centred; menus and the tray adjusted.
- 1804A a control channel: a named pipe only this Windows user in this session can open; one command, one answer
  (status, quit, restart, windows, panel open/close/pin/unpin, alert, picture, log, setting get/set); the same commands
  from a terminal as "Roda.exe /ctl <command>".
- 1805A Roda.Mcp.exe in the repository (never installed for users): MCP tools over the control channel, plus build,
  quit, start and wait-until-ready; listed in the repository's .mcp.json; C# with the official MCP library for C#
  after its licence is checked (no GPL).
- 1806B the control channel is in every desktop build, off until "Developer tools" is ticked in Roda Settings; never in
  RodaPE. /quit stays in every build.
- 1807A Roda notes Explorer's taskbar setting in a file when it starts and deletes it on a clean end; if the note is
  still there, the watchdog (on an unexpected end) and the next Roda start put the setting back.
- 1808A no title-bar pin on windows that report no title-bar buttons (Claude, Chrome, VS Code, Teams draw their own).
  Checked live 6 Dec: Claude reports none (no pin). Chrome does report three buttons, but gives no button-shaped place
  for any (zero-wide, window-wide or zero-high); on the 125% screen the system button width put the pin on Chrome's
  minimise button. Now a window that claims buttons but places none sensibly gets no pin either. Character Map
  (a classic window) keeps its pin. The "small screen" is 2560x1440 at 125%; tools not DPI-aware see it as 2048 wide.

Answers of 6 Dec 2026 (page roda-1809), with the owner's notes in his words:
- 1809C sign in as another user: "Run as another user..." for programs now (right-click in the app bar and the
  launcher; Windows asks for the password, Roda never sees it), and a VM signed in as the other user through the
  machines menu (1782B). The owner: "Remember that other windows versions allow several people logged into one instance."
  So on editions that allow several sessions (Windows Server with Remote Desktop Services, Windows 10/11 Enterprise
  multi-session), a second user's session on the same machine can be opened over remote desktop and shown like a VM.
  Detect the edition; on Pro/Home only "Run as another user" and VMs.
  Agreed with the owner 6 Dec ("perfectly acceptable"): Roda detects whether this machine allows several sessions,
  whatever the reason (Server, Enterprise multi-session, or a termsrv.dll patch or RDP Wrapper the user applied
  themselves) and then offers the second user's session in a window. Roda never patches termsrv.dll or ships RDP
  Wrapper: the Pro/Home licence allows one user at a time, antivirus flags it as a hacking tool, Windows updates
  break it (risky for 1812C), and it changes a protected system file.
- 1810C remote desktop: a saved-connections list that opens Windows' own Remote Desktop program now; sessions inside
  Roda's own windows next. Passwords in Windows' Credential Manager only. The owner: "I want the remote desktop interface
  to be similar, if not a part of the VM interface."
- 1811B RDP and SSH (SSH opens in Windows Terminal with Windows' own ssh); VNC on the roadmap as Later.
- 1812C out, an action-centre alert while someone is connected in, and a switch for letting others in. The owner: "I need
  to remote desktop into this machine from work. If it is going to run Roda, it must allow it. It needs to be a
  setting, I cannot have it ask seperately each time I need it." So: a lasting setting (on stays on; only changing it
  needs administrator rights, once), and Roda must work as the shell inside an incoming remote desktop session. Check
  that in the VM round. Windows Home cannot accept remote desktop; say so in the setting there.
- 1813B one "Machines" menu in the menu bar: virtual machines, WSL and remote computers together; the launcher finds
  connections by name too.
- 1814A the roadmap gets section 3i (1794-1808) exactly as shown on the page, and 1621B's note now points to the app
  bar. Roadmap rows for 1809-1813 still need their wording approved on a later page.
- 1815A (page roda-1815) the roadmap gets section 3j (1809-1813) exactly as shown on the page, and a
  Later line for VNC (1811B).

Answers of 6 Dec 2026 (page roda-appbar), the app bar's open points; all six as recommended:
- 1816A a program with several windows: one line per program, its windows' titles as small lines under it.
- 1817A a click on a running program brings its last-used window forward; Shift+click or a middle click starts a
  new copy. 1818A every screen's app bar lists all open programs. 1819A 260 px wide.
- 1820A pin by right-click or by dropping a program or shortcut on the app bar; order by right-click Move up/down.
- 1821A an "App bar" tick on Roda Settings' Taskbar page, on by default.

Answers of 6 Dec 2026 on themes (page roda-themes, themes thread), with the owner's notes in his words.
Scope of the thread, his "B": fix what is broken, then follow Windows' light/dark (1652A) and a see-through look.
- 1873C the five old Cairo themes (Fade, Flat, Flat Accent, White, MiniMeow) are deleted. The owner: "We want to add a
  glass and a metal theme in addition to light and dark. Those will not be Ianitor Light and Dark, but belong to Roda,
  even though we first created them in Ianitor (actually Dossier, but you know)."
- 1874B Ianitor Light is Default's light partner. The owner: "Roda default is Cairos shape. Ianitor Light is Rodas shape."
- 1875B a "Follow Windows' light/dark setting" tick with two lists (theme when Windows is dark, theme when it is
  light). The owner asked: "Is windows dark/light even reachable through Roda?"
- 1876A follow Windows mode (the taskbar and Start setting), not App mode.
- 1877B try to switch Windows' own parts back live; where Windows will not, an action-centre alert "Restart Roda to
  finish the light theme" with a Restart button.
- 1878B see-through is blurred glass, on all four surfaces (menu bar, action centre, app bar, RodaBar).
- 1879B see-through is a setting under the theme, Off to Strong in a few steps, off by default.
- 1880A "Blur behind" moves under the see-through setting on the General page, covers all four surfaces, greyed out
  while see-through is Off; the current value is kept.
- 1881A the do-not-disturb switch becomes a sliding switch in the theme's colours (outline off, highlight on).
- 1882B Windows' accent colour as Roda's highlight: a line on the roadmap's Later list, not built now.
- Round 2 (same page), opened by his notes:
- 1883B rename outright: Ianitor becomes Dark, Ianitor Light becomes Light. The PE gets its "IanitorPE" menu-bar name
  from a setting Ianitor writes instead of from the theme. Ianitor's scripts (owntools\IanitorTheme.ps1,
  pe\panel\ianitor-menu.ps1 and ianitor-notae.ps1 read "Theme": "Ianitor Light") change in step, in the release that
  pins the next RodaPE. Until then Roda keeps reading the old names "Ianitor" and "Ianitor Light".
- 1884A Dark is the default. The base layer (Themes\Default.xaml, loaded under every theme) takes Roda's shape,
  "Default" leaves the list, and a saved Default (or one of the five deleted themes) lands on Dark. Cairo's shape goes.
- 1885A Glass is a theme with colours of its own made for being seen through (Dossier's dark glass layer, lighter
  lines, brighter text), starting at a strong see-through step; the 1879B setting sets how strong.
- 1886C Metal is a pair: Metal Light (brushed aluminium) and Metal Dark (graphite), as drawn on the page.
- 1887C a light/dark switch in Roda (a button in the action centre's strip and a line in Roda Settings, flipping
  Windows mode and App mode together), plus a "Windows colours..." link to Settings, Personalisation, Colours.
- Build choices (page roda-themes-build), all five as recommended:
- 1888A the menu bar's left-most button in Roda's shape: Roda's wheel (1870B mark) in the highlight colour and "Roda".
- 1889A the PE's name comes from the setting MenuBrandText (empty = Roda's button); a bridge in the PE build only:
  while that setting is missing and the saved theme is "Ianitor" or "Ianitor Light", the PE shows the doorway and
  "IanitorPE" as today. The bridge goes once Ianitor writes the setting.
- 1890B menu shadows on the desktop build, none in the PE build (445A kept there).
- 1891B each theme keeps its own see-through step: Glass starts at Strong, every other theme at Off.
- 1892C the light/dark switch always takes Roda along to the theme in the matching list, without touching the
  "Follow Windows" tick; the tick only decides whether Roda follows changes made elsewhere in Windows.
- Settled by rule, not asked: until Ianitor pins a RodaPE built after this change, Dark is saved as "Default" and
  Light as "Ianitor Light"; Glass, Metal Light and Metal Dark are saved as they are; see-through steps are Off, Light,
  Medium, Strong.
- Slices 4-6 (page roda-themes-build-3), all three as recommended: 1893A the roadmap gets section 3o,
  the 1652A note and the two Later lines exactly as shown; 1894A the message to Ianitor (MenuBrandText, the theme
  names, PE Dark saved as "Ianitor", Metal Light is light) goes now, as shown; 1895B the live test of follow-Windows,
  the switch and the blur runs on the test PC now, with Windows put back to the mode it had.

Answers of 6 Dec 2026 (page roda-menubar), the menu bar's new choices; all seven as recommended.
Colours, blur and shadow belong to the themes thread and were not asked. The left side is the Roda menu, Programs, About
and Stacks; the right side is everything else.
- 1900B one "Menu bar items" list on the Menu Bar page, in the bar's order: a tick for each right-side item (tray, camera,
  action-centre button, keyboard layout (new), clock, search box) and the place (menu bar or action centre) for Wi-Fi,
  volume, battery, Bluetooth and brightness. The Volume and Network ticks go into their item's place: one switch per
  item, every change at once, no restart. The same ticks on a right-click of an empty part of the bar, with "Menu bar
  settings..." at the bottom. The left side keeps its ticks; the tray's own settings stay in their group.
- 1901C the right side's order is yours: drag an item along the bar, or up/down in the 1900 list; one saved order. The
  five movable items' existing drag (bar to panel) also sets their place in the row. Not the left side, not the tray's
  own icons (874).
- 1902B the Roda menu: a tick for every entry (the Hibernate tick moves into that list), and your own entries at the top
  (program, folder, command, separator), added and ordered in Settings. system-menu.txt keeps working (Ianitor, RodaPE).
- 1903A a Clock group on the Menu Bar page: 24 or 12 hours, seconds, weekday, date, week number (898); the format string
  stays as "Custom". Other time zones: not now (B was not picked).
- 1904 Keep as is: the bar stays 29 px (1803A); no size setting.
- 1905C pick the screens on a drawing of the screens, and full or short bar for each; a short bar is the left side, the
  clock and (when built) the desktop icon, with the tray and the rest on the main screen.
- 1906A one "Keys" list on the Menu Bar page: every menu and item that can open by key (Roda menu, Programs, calendar,
  search box, action centre, later Machines and the desktop list), each with a key you set or Off; a key already held
  by Windows or another program is shown as taken.

Answers of 6 Dec 2026 on the clock (page roda-menubar\clock.html), with the owner's notes in his words. They
add to 1903A. The owner also said: "You never asked me for MY ideas, just went off on your own. I would like to see if any
other open source projects for clocks exist - I can imaging offering a count-down, a count-up, and there are several
other time standards out there besides the 24/12 clock." So the clock build waits for a survey of open-source clocks
and his own ideas (next page from 1915).
- 1907C a small round face (beside the text or instead of it) and the time in words, both choices in the Clock group.
- 1908A a hover card: full date, week number, day of the year, UTC, time signed in, the world clocks.
- 1909B Roda's own month view (week numbers, Norway's public holidays computed by Roda, arrows, back to today), plus
  .ics calendar files added in Settings, read only, their days marked and named on hover. The owner: "This is very nice,
  for those of us that have a Rainlendar memory."
- 1910B named world clocks (Windows' time zones) in the clock's menu and the hover card, each with a tick to show it on
  the bar, dimmer.
- 1911B countdown timer and stopwatch in the clock's menu, the running one on the bar (click to pause or stop), and
  named alarms (once or on chosen weekdays); endings are action-centre alerts, no sound (1766).
- 1912A right-click the clock: copy the date and time as local, ISO 8601, long date, Unix time; middle click copies the
  first.
- 1913A a working-day line under the clock (hours and free days set in the Clock group; off by default). The owner: "very
  good idea".
- 1914A an action-centre alert when Windows' last time sync failed or the clock is more than a minute off; "Set the
  time now" in the clock's menu (administrator rights asked by Windows).
- The owner's own picks (6 Dec, in chat, after the survey roda-menubar\clock-survey.md): "count-down,
  count-up, Swatch beats and a binary clock, hexadecimal and french decimal time", and "Can we add a gregorian calendar
  conversion?" Decided: all of these are built. Count-down to and count-up from named moments or dates; Swatch Internet
  Time (.beats), a binary clock, hexadecimal time and French decimal time as clock faces; a calendar converter between
  the Gregorian calendar and the calendars .NET carries (Julian, Hijri, Hebrew, Persian, Japanese era, Chinese and
  Korean lunisolar, Thai Buddhist), both ways. Still open, for the next page (from 1915): where each shows (bar, hover
  card, clock's menu) and how the converter looks.

Answers of 6 Dec 2026 on clock faces, counts and the converter (page roda-menubar\clock2.html); all nine
as recommended. The owner's ideas first, in his words: faces show "either instead of the clock or in a box beneath the
clock. toggle switch. For calendar conversion, we need to show both at the same time"; counts are set "from the clocks
menu. both is also good" (Settings too); "We need to build a really smart search bar that accepts system requests"; the
converter is a "small window - open for critical suggestions". Then, on 1911B: "the stopwatch function sounds like
something that is for the AC - and we can pin that open if we need to see it, otherwise it should show a toast message
when it completes countdown." So the countdown timer and the stopwatch live in the action centre (not on the bar), and a
countdown's end is a toast (an action-centre alert, no sound). Faces, counts and today's other-calendar date stay with
the clock; the converter is its own window.
- 1915B each face (text, round, words, .beats, binary, hexadecimal, French decimal) has one switch: Off, On the bar
  (instead of the clock; one face at a time) or In the box (several, one line each); in the Clock group and at the
  bottom of the clock's menu.
- 1916A the box beneath the clock opens when the pointer rests on the clock, above the hover card (1908A); a pin in its
  corner keeps it open (the toggle; also in the clock's menu). It keeps clear of the right-most 150 px (a maximised
  window's buttons) and never shows over fullscreen.
- 1917A binary clock as digit columns (four dots, 8-4-2-1, per digit of hh:mm[:ss]).
- 1918C today's date in a chosen calendar beside the Gregorian date, never instead of it, with the faces' switch: a line
  in the box ("23 November 2026 Julian (Old Style)") or on the bar, dimmer ("23 Nov O.S.").
- 1919B a count has a name, a date (time optional), an "every year" tick and the faces' switch (Off / box / bar, on the
  bar beside the clock); counted in days, or days-hours-minutes near the end, or working days (skipping 1913A's free
  days and 1909B's public holidays). Added from the clock's menu (Count-down... / Count-up...) or the Clock group.
- 1920B the converter window ("Convert dates..." in the clock's menu): Gregorian left, a chosen calendar right, both at
  once, type in either; the weekday under both; a calendar outside its .NET range greyed with the range shown; the
  historian's line: the double date to copy ("25 October / 7 November 1917"), a country list saying which calendar was
  in civil use there on that date (Roda's own table: Norway/Denmark 1700, Britain 1752, Bulgaria 1916, Russia 1918,
  Serbia and Romania 1919, Greece 1923, ...), warnings for the lost days, for proleptic Gregorian dates before 1582 and
  for the 25 March year start (Britain before 1752, "1720/21").
- 1921B while a timer or the stopwatch runs, a small mark (no numbers) beside the clock; a click opens the action centre.
- 1922A named alarms (1911B) live in the action centre with the timers and the stopwatch.
- 1923B the smart search box is its own roadmap item and thread (his ideas and a launcher survey first); this build
  teaches it the clock's requests only: "timer 25", "stopwatch", "until 24.12", "since 1.1.2026", "25.10.1917 os".

Answers of 7 Dec 2026 on the action centre's timers, stopwatch and alarms (stopwatch thread, branch
claude/stopwatch-4bed05, page roda-stopwatch). Ruled first, in the main thread, on a screenshot of the
6 Dec block ("It looks like a settings page"): "A plus B". A: the block is folded away behind one clock icon in the
panel's second strip; while something runs, a live card above the alerts (time, Pause, Stop) until it ends or is
stopped; nothing when nothing runs; a pinned panel keeps the cards in view. B: the open block redone to look good,
buttons only ("5 / 10 / 25 / Other..." and "Add alarm..." open a small box). The owner had no stopwatch ideas of his own
beyond that. All fifteen as recommended:
- 2170A the open block has three tabs (Timer, Stopwatch, Alarms), one part at a time; it opens on the tab used last.
- 2171A it opens in place, between do not disturb and the alerts; a second click on the icon folds it.
- 2172A it folds itself after a timer starts, an alarm is added, or the panel closes; the stopwatch tab stays open
  while in use.
- 2173A the live card: time, name, Pause, Stop, a thin amber line for a timer's time left, and Lap on the stopwatch's.
- 2174A a lap list: number, lap time, total, newest on top, fastest green and slowest amber from three laps.
- 2175A several timers at once, each its own live card, soonest to end on top; "Other..." can name one.
- 2176 Keep as is: one stopwatch.
- 2177A timers and the stopwatch are saved and carry on through a restart; a timer that ended while Roda was off
  gives its alert at start ("ended at 14:05, while Roda was not running").
- 2178A right-click: Copy time, Copy laps (tab-separated, pastes into Excel as columns).
- 2179A a hollow mark beside the clock while something is paused and nothing runs.
- 2180A "Other..." is a box for the length in the search box's words ("25", "1:30", "90s", "2h") and an optional name.
- 2181A "Add alarm..." is one box: time, optional name, seven day buttons (none = once); a click on an alarm edits it,
  right-click removes it.
- 2182B the three presets are set in the Clock group of Settings (5, 10, 25 to begin with).
- 2183A the "timer has ended" alert has "Again".
- 2184A an alarm's alert has "Snooze 10 min" (a live card counts down to it).
Fixed without a card (plain faults): the timers counted by the wall clock (summer time moved them an hour), Lap while
paused added the same lap again, and the display ticked while the panel was closed.
Then, on the page: "these previews are beautiful". He asked for egg settings on the timer (and "there was something
else", not yet named). He chose an "Egg..." button with Soft / Medium / Hard (7 Dec 2026): it sits between the presets
and "Other..." on the Timer tab and opens a row of three chips and Back; each starts a timer named "Soft egg" and so on.
The lengths (default 6, 8 and 10 min, counted from when the water boils) are set on the "Eggs" line under "Timer
buttons" in Settings, Clock (Settings.EggTimes). An egg length reads "6:30" as 6 min 30 s, unlike the timer box, where
1:30 is 1 h 30 min (ClockRequests.TryEggLength, Eggs).
Build status (7 Dec 2026, branch claude/stopwatch-4bed05, not committed yet): all fifteen built. Roda.Clock:
ClockTimers keeps a list of ClockCountdown (UTC times), the stopwatch with lap totals (ClockLap, MarkedLaps, LapsText),
Snooze, StateLines/LoadState; ClockRequests.TryLength/TryPreset. Settings: ClockTimerState and TimerPresets (Clock group
"Timer buttons"). Action centre: TimersButton in the tools strip, TimersHost (tabs) and LiveCards in PanelWindow.xaml,
PanelWindow.Timers.cs rewritten; alerts carry "Again" / "Snooze 10 min" (ActionCentreHost.Clock.cs); the bar's mark is
filled or hollow (Clock.xaml.cs). The tick runs only while the panel shows. Not tried live yet.

Answers of 8 Dec 2026 on tidying the clock's menu (start-time thread, branch claude/clock-menu-decisions; page
roda-clock-menu). The owner found the menu "pretty messy" on the real PC. Not built yet: build on a new
branch from main, and show him a mockup of the box (2425B) before building it.
- 2420B only the faces that are on (on the bar) keep their line in the menu; the rest sit behind one "More faces" line
  with today's submenus. On the rejected A (every face with its own switch in one submenu): "A is insane. All of that
  belongs in settings, not on the extended view of the app. Why is the interface so you can have all the time and
  clocks at the same time? That is not happening."
- 2421B the menu's "Pin the box" becomes "Keep the box open", with a tick when on, next to "More faces".
- 2422A the last line (Cairo's "Open Date & Time settings", with Windows' calendar icon) becomes two lines, no icon:
  "Clock settings..." opens the Clock group in Roda's settings; "Windows' date and time..." opens timedate.cpl as now.
- 2423A "Set the time now" moves to the bottom group, after "Windows' date and time...".
- 2424 (his note, ruled as worded) "Count-down...", "Count-up..." and "Timer and stopwatch..." leave the clock's menu;
  only "Convert dates..." stays there. "Countdown and count-up are parts of the stopwatch, they don't have to be
  there." Takes back the menu half of 1919B and 1921B.
- 2425B no faces in the box beneath the clock: "only calendar and the settings lines we put in in the questions now."
  So a face is Off or On the bar only (takes back the box half of 1915B). As worded, the box holds the month view and
  the menu's lines; he did not name the world clocks: check them in the mockup.
- 2426B the timer and stopwatch stay in the action centre as they are: "it is a wonderful timer/stopwatch. It is just
  that it is an app of its own, we don't need to link to it from the clock anymore. It got too good".
His idea, worked out and built on 9 Dec (the next entry): "I can see the value of having a fancy clock in the
action center. Even a analogue/digital one." and "There should probably be a toggle between big clock and calendar in
the action centre, so they take the same space."

Answers of 9 Dec 2026 on the status panel's clock, calendar and task list (build thread for roadmap 3y's task list
row and the 8 Dec big-clock idea; decision page with mockups). Slices 1 and 2 are built (see "Built" below).
- 2546A the block is always shown, under the two rows at the top of the panel, above the alerts.
- 2547A a toggle: the block shows either the big clock or the month view, flipped by small signs in its corner; it
  remembers the last one. The date and week number stay in its top line.
- 2548C the big clock's look is a choice in the Clock group of Roda's settings: round face and digits (start value),
  round face only, digits only. The owner, same day: "we should be making some options for the clock face. I want one of
  them to be based on the Vostok Komandirskie. I think that should be legally okay, Rolex probably not". So more faces
  follow, on a mockup page of their own.
- 2549B the task list is a third state of the same block (clock, month view, tasks), one at a time. (The suggestion
  was a box of its own under the block; he chose the shorter panel.)
- 2550A tasks are kept in a plain Markdown file, tasks.md, one checklist line per task with due: and done: dates; it
  starts in Roda's settings folder, Settings, Clock can point it at another file, and Roda reads it again when it
  changes. Provider tasks can come later beside it (3z).
- 2551A a line at the bottom of the list to click and type into; Enter adds and keeps the line ready, Esc gives the
  keyboard back; a click on a task's text edits it. Dates as the search box reads them; the search box learns "task ...".
- 2552B a late or due task turns amber and moves to the top, its day is marked in the month view, and one alert a
  day (the first time Roda runs that day) says what is due and what is late. No time of day on a task.
- 2553A (asked in chat, 9 Dec; the owner: "What is really the difference between icon and buttons in the side panel, and
  why should we treat them differently?") the panel's two top rows become one group with no dividing line, and all
  eight items (Wi-Fi, volume, battery, Bluetooth, brightness, light/dark, timers, do not disturb) can move between the
  menu bar and the panel. The pin stays in the panel. The group wraps to two lines.
  - Built 10 Dec 2026 (branch claude/top-group-2553a-4ecff3). The three buttons are BarObject.LightDark, Timers and
    Dnd, added to Placements (Placements.IsPanelButton names them). The saved text is unchanged in form, and a name
    missing from it means "in the panel", so a settings file from before 2553A keeps the three buttons in the panel.
    Parse now takes only the names themselves, not numbers ("7" would have been Timers).
    The panel: one WrapPanel, TopGroup in PanelWindow.xaml (the dividing line and the second row are gone). RebuildStrip
    puts the pin first, then whatever is placed in the panel in Placements.All's order: the icons, then light/dark,
    timers, do not disturb. With the pin and all six icons (Keyboard counts as an icon) that fills a line, and the
    three buttons go on the second. The panel keeps its own three buttons and moves them in or out. They move the same
    two ways as the icons (right-click, drag; BarObjectUi.AttachMoving).
    The menu bar: BarButtonItem (Roda.ActionCentre), made through BarObjects.CreateControl and PlacedMenuBarExtension,
    styled like the status panel's own menu bar button. Light/dark runs SwitchLightDark (ActionCentreHost.RunCommand).
    Timers does what the clock menu's timers already did (ClockHub.ShowTimers): it opens the panel and shows the live
    cards, or the block when nothing is going. While a timer runs it is amber with a dot. Do not disturb switches it
    by hand (ActionCentreHost.SetDoNotDisturb, also used by the panel's button). It is amber while do not disturb is
    on, by hand or automatically, and its tooltip has the same status line as the panel's.
    Order on the bar: new ids LightDark, Timers and Dnd in MenuBarItemOrder. By default they sit just left of the
    status panel's own button, and they can be dragged along the bar like any item (1901C). A saved order from before
    2553A gets them after the search box. The "Menu bar items" list in Settings shows them as Place switches; with the
    status panel off they are greyed ("needs the action centre"), and in RodaPE "not in RodaPE".
    Texts: "Timers" (Nedtellinger) and "Light/dark" (Lys/mørk) are new in texts.json. Tests: PlacementsTests (6 new)
    and MenuBarOptionsTests (the default order, plus an order saved before 2553A).
    Seen in a preview program on 10 Dec (Roda's dark theme, drawn off screen, no Roda started): the group on two
    lines; moving icons out shortens it; the three buttons moved out leave the pin alone; moved back they return to
    their places, and the saved text is empty again. The menu bar's three buttons: timers amber with its dot while a
    timer runs, do not disturb amber while on.
    Tried live 10 Dec, 08:58 to 09:01 (this branch's build as the owner's desktop, driven through the control channel).
    Seen: the panel's group on two lines (pin, Wi-Fi, volume, battery, keyboard and light/dark; then timers and do not
    disturb). With the three moved to the menu bar (the setting), they stood just left of the status panel's button,
    in the bar's own light colour, and the panel's group was one line. A one-minute test timer made the bar's timers
    button amber with its dot, and it went back to light when the timer ended. Moved back, the panel was as before.
    Not tried by the thread (the control channel cannot click or drag): clicking do not disturb or light/dark on the
    bar, and the right-click and drag moves.
- Clock faces (9 Dec): a face after an old Vostok dress watch (his photo: cream dial, wedge markers, numerals at 12
  and 6, tapering hands) and one after the Komandirskie, each also with a 24-hour dial ("Some vostoks also has a 24h
  dial. I want that as an option"). Our own drawings; the Vostok name, logo and text lines are left off (the owner:
  "Leave vostok off and that is fine"). The faces' working names are Plain, Dress and Commander; a "Face" line in
  Settings, Clock picks one. Answered on the faces page, 9 Dec, all four as recommended:
- 2554A a tick "24-hour dial" under the Face line; it works on every face, Plain included.
- 2555A a 24-hour dial has 24 at the top (midnight up), as on Vostok's 24-hour watches.
- 2556C a "Dial" line shown when the face is Commander: black (start value), green, blue or cream.
- 2557A Dress and Commander keep their own colours in every theme; Plain follows the theme.
- Renamed 10 Dec 2026 (the owner, in chat): Dress is now Classic. "The Word 'Dress' IS Norwegian. It should be 'suit'.
  For this watch, let's just call it 'Classic'. I don't see the point in translating the clock names from English. It
  is their style." So the faces' names (Plain, Classic, Commander, Skeleton) are in texts.json's "_keep" table and
  are shown in English in every language; the dials' colours are still translated. A saved "Dress" reads as Classic
  (StatusClock.ParseFace); the dial's saved setting keeps its name, StatusPanelDressDial. The Norwegian "Kjole" came
  from a Claude thread's commit bca7b502 (9 Dec 2026), not from the owner.
- Built 9 Dec, slice 1 (2546A, 2547A, 2548C): the drawings moved to src/Roda.ActionCentre/ClockVisuals.cs (public;
  ClockMonthView has an inPanel look, PlainFace is the big face) and are shared by the clock's menu and the panel.
  The block is ClockBlock in PanelWindow.xaml, built in PanelWindow.Clock.cs; its words and hand angles are
  Roda.Clock.StatusClock (tests: StatusClockTests). Settings: StatusPanelBigClock, StatusPanelBlockView; Settings,
  Clock has the "Status panel / Big clock" line. A click on a day names its holiday and .ics events under the month.
  Not tried live yet. Left for later slices: the tasks (third state), Dress and Commander, the 24-hour dial, 2553A.
  Known: the block's date words (weekday, month) are English in every language, as in the box beneath the clock.
- Slice 1, changed the same day while the owner looked at it live: the round face beside the digits is 180 px (the
  mockup had 150; "Lots of space around the clock"), and the pin is tilted 45 degrees in the status panel and the app
  bar. The owner saw slice 1 live and flipped the block himself.
- 10 Dec 2026: the 45-degree turn above was a misreading. The owner's "angle this icon 45 degree towards us" means tipped
  in depth, as a pushpin looks when it is pushed into a cork board ("Titled towards me, as a pushpin would look when it
  is actually used, ie. pushed into the cork panel"). He gave a picture of pins in use and chose its top row, sixth,
  mirrored and then flipped top to bottom: the round head nearest, at the upper right, the waist, and the collar at the
  lower left where the needle goes in. Built as a 3D shape tipped 45 degrees with hidden lines removed; approved as
  PIN-CANDIDATE-9AD8C562 ("those are what I wanted"). It replaces the pin in all six places: IconPin in
  EdgePanelStyles.xaml (24 grid: the status panel and the program panel), IconPin in RodaBar.xaml (the same drawing on
  the 16 grid: the window bar's button mark and its "Keep on top" menu line), PinShape in TitleBarPins.cs (16 grid:
  the pin on each window's title bar) and the clock box's pin in Clock.Box.cs (16 grid fitted into 14 px). Keep the
  four copies alike; the 16-grid string is in the "_keep" list of texts.json. Pinned (or kept on top), the pin is filled amber
  and its part lines are drawn in the colour behind it (PanelWindow.PinCutBrush; RodaBarRise on the title bar). On the
  16 grid the line is 1.1 (other glyphs 1.4) so the parts stay apart. The generator is outside the repo (a WPF script
  in the scratch folder roda-pin-tilt-preview).
- 10 Dec 2026, the same morning: seen live, the pin did not change between pinned and unpinned, only its colour (the owner:
  it "did not change state between pushed and unpushed"). Unpinned, it is now the same pin out of the cork, its needle
  showing past the collar toward the lower left: IconPinOff (24 grid, EdgePanelStyles.xaml; the same 3D drawing with a
  needle, fitted to the grid, so its head is a little smaller than the pinned one's) and IconPinOff on the 16 grid
  (RodaBar.xaml, the "Keep on top" menu line), PinShapeOff (TitleBarPins.cs) and PinOut (Clock.Box.cs). The SHA-256 of
  the 24-grid string begins 7CD28B0D. Pinned stays 9AD8C562. The owner saw it beside the old flat pin, tilted (C), on the
  title bar of a small window, and chose it ("A: needle showing").
- 17 Dec 2026, replaced (the owner, from his caret with a dot: "new pushpin idea"; thin lines, "lock it", "build them into Roda"):
  the two cork pins above are gone from all five places. The pin is now two icons of the thin set, Icon.PinOut (the whole needle,
  no shadow: not pinned, not kept on top) and Icon.PinIn (stuck in, the lower arm of the caret as its shadow: pinned, kept on top),
  in Roda.Common/Icons/Thin.xaml (names in IconSets.PinIn and PinOut). The head is teal (0E9AA7) dead centre, the shadow
  grey-blue (8B93A1), the needle the text colour or the plate ink (PanelWindow.SetPinLook). The host sets Width and Height.
- Built 9 Dec, slice 2 (2549B, 2550A, 2551A, 2552B), the task list:
  - The store is src/Roda.Clock/ClockTasks.cs (TaskList: the lines of tasks.md, the order, add, tick, edit, remove;
    ClockTasks: the due labels, the day typed at the end, the day's alert) and TaskStore.cs (the file: written after
    every change made here, read again 0.4 s after it was last touched on disk; a byte order mark and the file's line
    ends are kept). Lines that are not checklist lines, and task lines nobody changed, are written back as they were;
    a changed task is written as "- [ ] text  due:2026-12-11". A ticked task keeps its due: beside done:, so
    unticking brings the day back. Tests: ClockTaskTests. Shared as Roda.Clock.ClockHub.Tasks.
  - Order: late (the longest late first), due today, dated (the nearest first), undated, done last (the latest done
    first). Labels: "2 days late", "today", "Fri 11 Dec" (with the year when it is another year's).
  - The day at the end of what is typed: today, tomorrow, a weekday (mon ... sunday: the next one, never today),
    day.month[.year] ("12.12": the next one ahead) or 2026-12-11. English words only. A day alone is not split off.
  - The file: Settings.TasksFile (empty = tasks.md beside settings.json), Settings, Clock, "Tasks file" with
    "Choose..." and "Roda's own file". The file is made when the first task is added.
  - The block: a third sign, StatusBlockView.Tasks, PanelWindow.Tasks.cs. The list scrolls inside the block's 212 px.
    A ring ticks a task off or on again. The line at the bottom: Enter adds and stays ready, Esc gives the keyboard
    back to the window that had it; a small line under it says what Enter will do ("Enter adds it, due Fri 11 Dec").
    A click on a task's text edits it in its place, the due day written after the words as 11.12.2026; Enter saves,
    and an emptied line removes the task (not asked: the only way to remove a task from the panel). While typing, the
    panel does not close when the pointer leaves it. The panel takes the keyboard with Native.TakeFocus and hands it
    back the same way.
  - Due days: a short amber line under the number in the month view (it takes the place of the events' dot; hover and
    a click name the tasks too). One alert a day (source "Tasks", blue, "1 due today, 1 late" and the names), at
    start or when midnight passes while Roda runs; Settings.TasksAlertDay remembers the day, also a day with nothing
    due. Do not disturb holds it like any normal alert.
  - The search box: "task order printer ink fri" gives "Add the task: order printer ink (due Fri 11 Dec)"; Enter adds
    it and opens the status panel on the list. Not asked: when a program matches the same words ("task manager",
    "task scheduler") the task row is not chosen at once, so Enter still means the search; Down reaches the row.
  - Tried live 9 Dec (the `roda` MCP tools did not connect, so Roda was built and started by hand and driven through
    its control pipe). Seen working: the list, its order and labels; typing in the "Add a task" line (the keys reach it
    in the no-activate panel), Enter adds and keeps the line ready, Esc gives the keyboard back to the window it came
    from; a click on a task's text edits it in place; the ring ticks (and writes done:DATE); the file is followed
    within a second; scrolling with nine tasks; the due line in the month view; the day's alert ("Tasks: 1 due
    today, 1 late"); "task ..." in the search box adds a task. Found and fixed: the scrollbar sat over the due labels
    (the rows now keep 14 px clear while it shows). Added at the owner's request: a done task shows "done Tue 8 Dec"
    (ClockTasks.DoneLabel). Seen, not fixed: the first ring click after another program has been in front is slow
    (noticeable delay; other clicks in the panel are only a little slower; the task code is the same path as Add and
    Edit, so it is probably the no-activate window's first click). Not tried: the "Tasks file" line in Settings,
    Norwegian, the timers' "Other..." and alarm boxes (they still only call Focus(); not changed). Left for later
    slices: Dress and Commander, the 24-hour dial, 2553A.
  - Built 9 Dec (branch claude/space-commands): `ClockRequests.ParseTyped` (a leading space makes the typed text a
    command; all clock requests and task), used by the search box's clock row and quick Enter; the "program matches
    the same words" exception is gone. NOT built: the bold verb in the typed text (a plain TextBox cannot bold one
    word; it needs a layer over the box), the help line. Not tried live yet.
  - Decided by the owner 9 Dec after the live try (2558A): an emptied edit line removing the task stays
    as built. Commands in the search box start with a space: a leading space plus a known verb (task, timer,
    stopwatch, until, since, the old/new style dates) is a command and the verb turns bold; the same words without
    the space are a plain search. This replaces the "no match for the same words" rule for "task ...", and it holds
    for ALL clock requests, not only task, so it is its own change (parsing in Roda.Clock.ClockRequests, the search
    box in Roda.Search.Shell/FileSearchBox.xaml.cs, texts, tests). Open for it: the bold in the typed text needs
    a layer over the plain TextBox (or the bold sits in the result row only); a help line so the mode can be found;
    "task ..." without the space stops being a command.
- Built 9 Dec, slice 3 (2554A-2557A), the faces and the 24-hour dial (branch claude/slice3-faces-bc2275):
  - Settings, Clock, "Status panel": a "Face" line (Plain, start; Dress; Commander), a tick "24-hour dial" (every
    face), and a "Dial" line (Black, start; Green; Blue; Cream) shown only while the face is Commander. Saved as
    Settings.StatusPanelFace, StatusPanelDial24, StatusPanelCommanderDial; parsed by Roda.Clock.StatusClock
    (ParseFace, ParseDial, BigClockFace, CommanderDials; tests in StatusClockTests); read by the panel through
    IActionCentreOptions.ClockFace, ClockDial24, CommanderDial. The block redraws on the next tick after a change.
  - Drawings: src/Roda.ActionCentre/WatchFaces.cs, WatchFace (Dress and Commander) on the mockup's 140 grid, scaled;
    both keep their own colours in every theme (2557A). PlainFace got a 24-hour mode (24 ticks, 24 / 6 / 12 / 18 in
    the muted colour, theme colours as before). On a 24-hour dial the hour hand goes round once a day with midnight
    up (2555A): StatusClock.HandAngles(t, dial24). All faces share IBigFace.Update(time).
  - Commander: the date window at three o'clock shows the real day of the month (the mockup had a fixed 9); on a
    24-hour dial it takes the place of the "6". Dress on a 24-hour dial has numerals at 24, 6, 12 and 18 and a dot
    between the wedges.
  - Tried live through the control pipe (settings set one by one, pictures of the panel at 18:24): Dress, Dress 24,
    Commander black, Commander 24 green, Commander cream, Plain 24; all drew as the mockup, hands right for 18:24.
    Not seen yet by the owner. The block's buttons can be pressed without the pointer through
    roda-status-clock\uia-click.ps1 (UI Automation; AutomationId BlockClockButton, BlockMonthButton,
    BlockTasksButton).
  - After PR 54, same day (the owner, live): "we need a separate side panel menu": the status panel's lines (Big clock,
    Face, 24-hour dial, Dial, Tasks file) left the Menu Bar page's Clock group and have their own Settings page
    "Status panel" after Menu Bar (SettingsStatusPanelTab.cs; Show("statuspanel") opens it). "Black Commander is
    nice, blue and green just need something little extra", "it is the edge that feels off": the Commander's ring
    leans to the dial's colour, the blue and green dials have a soft glow from the middle, a thin bright line sits
    outside the ring (he likes it) and a soft dark groove inside it (the first try, a thin hard silver line, was "very
    rough"); the faces are drawn at 94 per cent inside their frame; Dress got two thin lines on its case.
    Then the owner sent his photo of the real watch ("this is the true bevel"): the Commander's ring is now a wide
    polished steel bezel (a light-to-dark gradient, a red dot at the top, the minute scale 10 to 50 upright with 40
    and 50 in red and the 30 on a dark plate), the dial sits inside it at 91.5 per cent; no text or logo from the
    photo. Redrawn after measuring the photo (19:40): the dial is about 73 per cent of the bezel's radius; from
    outside in a thin darker-grey edge, a flat mid-silver band with the five numbers (each on a raised block: a
    groove, a dark line with a bright one beside it, on each side; no plate behind the 30, "all or none"; the numbers
    follow the ring), and a bright sloped chamfer by the glass. The band's colour went back and forth: the photo's
    own CED5DB looked "all white" on the panel, so it is mid silver (B4BAC2 / 959CA6 / AAB1BA). Hands are sharp
    swords. The owner: "I think we have a good design now with the extra lines. It is just the matter of colouring
    right". A click on the round face opens a menu (face, 24-hour dial, Commander's dial): built, not yet tried
    with a real click. Open: "clicking on the clock face would be a better place to configure it" (the owner); "this one looks a bit
    strange" about Dress with the 24-hour dial (not said what; the wedges are sparse between four numerals).
  - Third try, 9 Dec 20:10 (branch claude/beautiful-villani-9dd858, not merged). The owner rejected the rings ("1996-era
    graphics", "you learned nothing from the white line debacle") and the flat zones, and gave two models: a
    brushed-steel commander's watch with a minute bezel, and a gold dress watch with a silver sunburst dial, open
    numerals at the even hours and sticks at the odd ones. WatchFaces.cs is rewritten: the parts that never move
    (the shadow under the watch, case, bezel, dial) are a picture worked out once, point by point (WatchPaint, 560
    pixels, four samples a pixel, kept per dial colour): the metal is shaded by how its surface faces a light at the
    top left, with the grain of brushed steel, the cuts beside each bezel number, a milled side, polished gold and
    the sunburst's rays; nothing is white (steel stops at 0.86, gold at 0.93). Numerals (Bahnschrift, as shapes),
    marks, the star, the date window and the hands (steel swords with a glowing middle, two-faceted gold, each
    with a blurred shadow) are shapes on top. The Dress is no longer the cream dial with wedges.
    Faces are drawn to PNG without Roda by roda-face-render (dotnet run -c Release -- out), so a try
    costs no restart of his desktop. Shown to the owner as pictures; not yet seen live.
  - 9 Dec 20:13 to 20:29: seen live ("These are gorgeous"). Every face now has dials, all treated alike (the owner:
    "why is the Dress watch treated differently than the commander", "should not both have a secondary popup menu"):
    Plain: Theme (follows the theme) or Dark; Dress: Silver or Dark; Commander: Black, Green, Blue, Cream. Settings
    StatusPanelPlainDial and StatusPanelDressDial (StatusClock.PlainDials, DressDials, ParseOf). The face menu is
    Plain, Dress, Commander, each with its dials in a side menu (choosing a dial chooses the face), then the 24-hour
    dial tick; he approved the mockup ("Perfect"). The Settings page has Face, one Dial line that follows the face,
    and the tick. The face menu works with a real click (his). Layout rounding is off inside the round faces (the
    Plain rim looked wobbly). Not yet seen live: the side menus and the dark Plain.
  - The Skeleton face, 9 Dec 20:52 to 21:10 (branch claude/skeleton-watch-6da54f, not pushed, not merged; the owner
    asked how a skeleton watch would be done and wanted a thread for it). The fourth face: the movement shows through
    a cut-out dial. src/Roda.ActionCentre/SkeletonFace.cs, built in layers like the other watches: (1) a still picture
    of the shadow, the bezel and the movement's dark floor; (2) the wheels, each a small picture that is turned, with
    a sheen on top that does not turn (so the light stays at the top left) and a soft shadow under it: barrel with
    its mainspring, centre, third and fourth wheels, escape wheel, pallet fork, balance and its hairspring (a line
    worked out anew at each frame, so it breathes); (3) a still picture with holes: the finger bridges (slim at the
    jewel, broad at the foot, cut edges that catch the light, Geneva stripes, rubies in gold settings, screws), the
    striped plate at the lower left and the dark chapter ring, with the shadows they throw on the wheels; (4) marks
    and thin blued hands as shapes. The bridges are one distance function (WatchPaint.BridgeDistance), so a bridge
    is moved by changing a few numbers; wheel places are in SkeletonPlan. Rates are Roda.Clock.Movement's, pure and
    tested (MovementTests): 21 600 beats an hour, the balance three swings a second, the escape wheel once in five
    seconds in thirty steps, the fourth wheel once a minute, the third eight times an hour, the centre wheel with
    the minute hand, the barrel once in eight hours; all set at every frame with the hands. Dials: Steel (steel
    bridges, brass wheels) and Gold (gilt bridges, steel wheels): StatusClock.SkeletonDials, setting
    StatusPanelSkeletonDial; in the face menu and Settings like the others; the 24-hour tick gives 24, 6, 12, 18 and
    dots at the odd hours. Pictures: roda-skeleton-render (dotnet run -c Release -- out). Shown to
    the owner as pictures at 21:06; NOT seen live: the motion, and what turning six pictures at every frame costs the
    processor, need a running Roda (ask him first).
  - 9 Dec 21:11 to 21:22, what the faces cost (2560B: bring it down before merging). Measured in a test window of
    the file renderer (dotnet run -c Release -- cpu), ten seconds a face, share of one processor core while shown:
    before: Plain 3 %, Dress 20 %, Commander 18 to 26 %, Skeleton 25 %. Two causes: the hands were set at every
    frame the screen draws (60 a second), and the hands' shadows went through a blur effect that was redrawn at
    every move. Now the hands are set by a timer, 20 times a second (the Skeleton 30, for its balance):
    WatchFace.HandPace and MovementPace; and the shadows are soft without the effect (a darker middle, a lighter
    wide outline). After: Commander about 2 %, Dress about 5 %, Skeleton about 8 % (3 % at 20 a second). The
    figures swing by a few points from run to run. Not seen live at the new pace.
  - 9 Dec 21:14 (2562A): the Plain face is Light or Dark in every theme and no longer follows the theme (the owner:
    "Plain has dark and follow the theme, but no light?", "follow the theme is not important here"). PlainDials is
    Light, Dark; a saved "Theme" reads as Light. This replaces 2557A for the Plain face.

Answers of 10 Dec 2026 on retiring the menu bar clock into the status panel's clock block (page roda-clock-retire;
branch claude/clock-retire-226cf1, on top of pull request 85's fold). The owner: the folded block "can replace the clock.
The only thing we are missing then, is a link back to time/date settings", and "there is a lot of particularities we
added, like how to copy time etc." Every feature of the old clock got a card. Answers, with his notes in his words:
- 2630C nothing on the menu bar where the clock was: the Clock item, its tick in the menu bar items list and its place
  in the saved order go. "The bar will disappear in another PR. There is no bar in the future. only the right panel."
- 2631A the clock's menu lines live in a menu on the block, as worded a right-click on the top line; his note: "click
  on the digital time to get the options." So a click on the digital time (the big digits, and the folded line) opens
  the menu too. Its lines: the copy lines (2632A), "Convert dates...", "Clock settings...", "Windows' date and
  time..." (timedate.cpl, the link he asked for) and "Set the time now" (the order of 2422A, 2423A).
- 2632A the four copy lines (local, ISO 8601, long date, Unix time; 1912A) at the top of that menu; a middle click on
  the top line copies the first, with the short "Copied ..." note.
- 2633A the six small faces (round, words, .beats, binary, hexadecimal, French decimal): the face chosen in Settings
  shows in the folded line instead of the time text; with Text, the format ticks' text as now.
- 2634A a hover card on the block's top line, folded or open, when the pointer rests on it: full date, week and day of
  the year, UTC, signed in, the working day's words. No pin of its own; the box pin and its Settings tick go.
- 2635A world clocks in the hover card only, as the box's table; the "On the bar" tick goes.
- 2636A today's date in the other calendar (1918C) as a line in the hover card.
- 2637B count-downs and count-ups get a fourth tab, "Counts", in the action centre's timer block (Timer, Stopwatch,
  Alarms, Counts), where they can be added and edited; Settings keeps its list too.
- 2638A the working-day line (1913A, off by default) moves under the block's top line, folded or open.
- 2639A the stopwatch mark beside the clock goes; the Timers button (2553A) shows a running timer.
- 2640A the calendar key opens the status panel with the block on the month view (unfolding it); a second press closes
  the panel.
- 2641A the Clock group moves from the Menu Bar page to the Status panel tab, under a "Clock" heading, without what is
  dropped above; "Clock settings..." opens it there.
Built 10 Dec 2026, all twelve, on branch claude/clock-retire-226cf1: slice 1 (2631A-2638A: the block's menu, hover
card, working-day line, folded face; PanelWindow.ClockMenu.cs, Roda.Clock/ClockCard.cs), slice 2 (2630C, 2635A,
2639A-2641A: no bar clock on the desktop build, the calendar key to the month view, Settings' Clock group on the
Status panel page) and slice 3 (2637B: the timer block's Counts tab, PanelWindow.Counts.cs; the counts are edited in
ClockCountDialog through IActionCentreOptions.AskCount, and the tab follows Settings' list). Tried live: slice 1
14:02-14:06, slice 2 14:32-14:36, slice 3 14:49-14:52. RodaPE keeps its menu bar clock (it has no status panel): the owner, 10 Dec 2026 15:36, "A": keep RodaPE's bar clock
until the bar itself goes.

Answers of 7 Dec 2026 on what the menu bar is for (page roda-topbar; survey of other systems' top bars in
survey.md and web-survey.md, same folder). Found first: the desktop build has no Places menu (the rename carried the PE's
About menu into both builds); 1930A, 1980C and 2012 assume Places, so it comes back on the desktop build (not built yet).
- 1924A the bar's job: go somewhere, and see the state of things. Left: places to go (Roda menu, Programs, Places,
  Machines, stacks, the current desktop). Right: what is happening now. Longer work goes into a menu, the box beneath
  the clock or the action centre; open windows stay in the app bar.
- 1925A the front program's name in bold after the left side, on that window's screen; a click opens a window menu
  (minimise, maximise, move to another screen or desktop, close). A tick in the 1900B list, on by default.
- 1926B the in-use sign (935A) covers microphone, camera, location and, where Windows records it, screen capture; where
  it does not, that line is left out and Settings says so.
- 1927A a Now Playing item from Windows' media controls, shown only while something plays or is paused: note sign,
  title (or hover only, a tick), click for previous / play-pause / next and the player's name. A sixth movable item, on
  the bar or in the action centre (1761's rule). Brings the now-playing part of 893 forward. Changed 7 Dec (media
  desktop thread): it shows only on the menu bar of the screen where the playing program's window is (a minimised
  window counts for the screen it comes back on); a player with no window counts for the media desktop's screen, or
  the main screen when there is none. The owner: "I do not want 'now playing' on the screens where the content is not
  shown."
- 1927A and 2119A, 7 Dec: on the media desktop's screen, Now Playing shows only on the media desktop's secondary bar
  (2142A), not on that screen's short menu bar (2119A: the Roda menu, clock and tray only). The owner: "A, only on the
  secondary bar".
- 1928A a » button: what does not fit goes behind it, from the far left of the right side's order (tray first); the
  clock, the in-use sign and the action-centre button never go; the left side and stacks keep their room first.
- 1929 Keep as is: no weather. The owner: "I hate weather plugins. look out the window."

Answers of 7 Dec 2026 on the Settings menu (page roda-topbar\settings.html). The owner asked why none of
1924-1929 added Settings, then: "I want a full-fledged settings, and we are going to build a Windows Settings hierarchy
with links." Links are Windows' ms-settings: addresses (Microsoft's list: learn.microsoft.com, "Launch the Windows
Settings app").
- 2040A a word menu "Settings" on the left, after Machines.
- 2041C Windows only: Windows' twelve categories in Windows' own order (Home, System, Bluetooth & devices, Network &
  internet, Personalisation, Apps, Accounts, Time & language, Gaming, Accessibility, Privacy & security, Windows
  Update), each a submenu of its pages, then Control Panel and Windows tools. Roda Settings stays in the Roda menu.
- 2042B three levels where Windows has a link for the sub-page (System, Display, Night light); the page itself is the
  first line of its submenu; a page with no sub-pages stays a plain line.
- 2043C a search line at the top of the Settings menu (filters every page by name and Roda's own list of extra words;
  Enter opens the first), and the smart search box (1923B) learns the same list.
- 2044A pages the PC lacks are hidden where Roda can tell (battery, touchpad, pen and touch, Wi-Fi, Bluetooth).
- 2045A "Control Panel" submenu: every applet this Windows has, A to Z, with "All Control Panel items" at the top.
- 2046A "Windows tools" submenu: the administrative tools this Windows has, A to Z (Computer Management, Device
  Manager, Disk Management, Services, Event Viewer, Task Scheduler, Registry Editor ...).
- 2047A pins you set: right-click a line, "Pin to top"; drag to order; right-click to unpin. The owner: "keep control
  panel and windows update pinned on top to start with", so a new install starts with those two pinned.
- 2048A Windows Settings and Control Panel are unticked in the Roda menu on a new install (ticks stay in the 1902B
  list; an existing install keeps what it has). Roda Settings stays.
- 2049A built now; while Roda is the shell and Windows Settings will not open, its categories are greyed with the
  reason (card 484); Control Panel and the tools work.
- 2050 Keep as is: desktop build only; RodaPE unchanged.
- 2051A Windows' own category icons (Segoe Fluent Icons) at the top level, in the theme's highlight colour; pages
  below are words only.
- Roadmap text (page roda-topbar\roadmap.html), all four A: 2052A two sections, 2053A section 3t (what
  the menu bar is for, with the Places fix), 2054A section 3u (the Settings menu), 2055A pointers added to card 935's
  note and to 893 in section 4. 3t also follows the owner's ruling in the AI-states thread: no feature-desktop or
  AI-session icons on the menu bar; a secondary bar under it on feature desktops' screens only (2142A, 2143).

Answers of 6 Dec 2026 on the Machines menu and feature desktops (VM-support thread; page roda-machines).
The owner opened the thread with "new thread Roda VM support" and picked A, "build the first Machines menu", adding: "but I
want to do some roadmapping. Also - I want to explore the idea of feature desktops, of running real or virtual desktops
with only a certain type of app on them in fullscreen, like it becomes a part of the desktop. This would work for a
media-type desktop or the VM-Remote-desktop". Found in the code first: no Hyper-V, WSL, VMConnect or remote desktop code
exists (the network menu only ignores Hyper-V's virtual adapters); Roda redraws its bars on screen changes and has a
manual "force software rendering" setting, but does not notice remote sessions connecting or dropping.
- 1930A a word menu "Machines" on the left after Places, always there; its sections (Virtual machines, WSL, Remote
  computers) show only what the PC has; with nothing in it, it holds "Add a remote computer...". Also: Hyper-V Manager.
- 1931A a plain click connects, starting a machine that is off first; the submenu opens on hover. The owner: "Keep a
  stop/shut down option handy, not let it run the entire startup." So while a machine is starting, stopping it is right
  there (the line and its submenu), and Roda never makes you wait for the start to finish before you can stop it.
- 1932C Connect opens VMConnect (any VM); "Connect with Remote Desktop" (Remote Desktop Connection through Hyper-V's
  console port, enhanced session only) is added to the submenu once proven on a test PC.
- 1933A Shut down, Save, and Turn off... (asks first: unsaved work in the VM is lost).
- 1934B Roda's own list of remote computers; "Add a remote computer..." offers, to tick, the computers Remote Desktop
  Connection remembers, .rdp files in Documents and hosts in .ssh\config (names, addresses, user names; never a password).
- 1935A an account not in Hyper-V Administrators: the section says so and offers "Allow my account to use Hyper-V..."
  (administrator rights once, Windows' own box; then sign out and in). Hyper-V off: the section is not shown.
- 1936B alerts only for what was not done from Roda: a VM that stopped or was saved on its own, a remote session that
  dropped, a start that failed (with the reason).
- WSL's Connect opens Windows Terminal with the distribution (follows 1811B; no card). RodaPE: no Machines menu.
- Feature desktops: a desktop given over to one kind of program that fills it as part of the desktop (a media desktop,
  a machine's desktop).
- 1937C a feature desktop lives on a whole screen or on a virtual desktop, chosen when it is made; the screen kind first
  (it works as the shell too and needs no undocumented Windows parts).
- 1938D the program fills the space between Roda's bars with no title bar or edges; a tick per feature desktop "Hide
  Roda's bars here" makes it truly full screen, the bars back when the pointer rests at an edge.
- 1939C a feature desktop holds one program (starts and closes with it, as a machine's desktop) or one kind of program
  (Roda sends programs of that kind there; the one in front fills it), chosen when it is made.
- 1940B a machine fills its feature desktop only through Roda's own remote desktop window (1810C step 2), Hyper-V VMs
  through their console port; no holding Windows' own windows edge to edge.
- 1941B a feature desktop keeps its numbered polygon, with a small mark beside it for the kind (a screen for a machine,
  a note for media).
- 1942A order of the work: 1. the Machines menu (Hyper-V, WSL, remote desktop, SSH, opening Windows' own programs);
  2. Roda's own remote desktop window (1810C step 2), VMs too; 3. feature desktops on a whole screen, machines first,
  then media; 4. virtual desktops (494) and feature desktops on them.
- Then the owner asked for a survey: which VM engines exist, how well Roda can drive each, open or closed, several images;
  and which remote desktop managers are open source and could give Roda code. Survey and cards 1943-1951 on
  roda-engines (the survey is on that page). Survey findings: Hyper-V, Windows Sandbox and VMware
  Workstation closed; WSL (MIT since May 2025), VirtualBox (GPL-3; Extension Pack closed, personal/school use only),
  QEMU (GPL-2), Multipass (GPL-3) open; free ESXi (8.0 U3e, April 2025) has write interfaces off; every open-source
  remote desktop manager (mRemoteNG, 1Remote, Remmina, RustDesk) is GPL/AGPL (ideas only); code can come from FreeRDP,
  Guacamole, Myrtille (Apache 2.0), MarcusW.VncClient community fork (MIT) and RemoteViewing (BSD-2) for the VNC Later
  line, SSH.NET and PuTTY (MIT). Answers 6 Dec 2026, with the owner's notes in his words:
- 1943A Windows Sandbox in step 1: a "Windows Sandbox" line with Start, Connect, Stop, shown only when the feature is
  on (uses `wsb`, Windows 11 24H2 and up).
- 1944D VirtualBox, then VMware, straight after step 1, before Roda's own remote desktop window. The owner: "Yes, but this
  is for testing and development, right? I don't want to force all the users to download vb and vmware." Answer: Roda
  never downloads, installs or bundles them; their part only shows machines of an engine the user already has, and is
  invisible otherwise. Installing them on a test PC for testing needs his yes first.
- 1945A QEMU gets a Later line on the roadmap (the owner first picked B and asked "What are the upsides of using QEMU?";
  after the answer in chat he changed it: "since we support qcow2 images in ianitor, we should have an engine to run
  it, I feel. include qemu in the roadmap"). As with 1944, Roda never installs or bundles QEMU; its part shows only
  when QEMU is on the PC. With QEMU there, .qcow2 disks (1948B) run in it directly, and its qemu-img is the converter.
- 1946A Later line: hypervisors elsewhere in the Machines menu with start, stop and state; Proxmox and another PC's
  Hyper-V first.
- 1947A one "Virtual machines" list with a small engine tag per line (left out with a single engine).
- 1948B "New machine from a disk or disc..." makes a Hyper-V VM from .vhdx/.vhd or one that boots an .iso; other
  formats converted only with a converter already on the PC; Roda brings none.
- 1949A WSL distributions of other programs hidden by a list of known names, "Show hidden ones" at the bottom.
  the owner: "We need to do a seperate pass on how we will handle docker and pods. Important to get right, and I have
  mixed experiences about all of them." OPEN: a separate pass on Docker, Podman and containers in Roda.
- 1950A Windows' own remote desktop control for Roda's own window, PROVISIONAL. The owner: "I need to see what Freerdp
  does worse than microsoft, because I am not in love with microsoft. I would prefer having a client we could pick apart
  and improve ourselves, f.e. the blackscreen bug after several connection breaks." Compared in chat 6 Dec (FreeRDP on
  Windows: no Remote Credential Guard yet, no Credential Manager or Windows Hello of its own, its Windows client the
  least kept, Roda would do drawing, keys, clipboard and screens itself, security fixes ours to ship, /vmconnect for
  Hyper-V unproven; for it: open, patchable reconnects, the same client on Linux, Roda can draw over it; the black screen
  is more likely the remote side, a client can only work round it). Then asked A probe first / B FreeRDP now / C keep
  Microsoft's. CONFIRMED 1950A, the owner: "1950a. We are probably going to spend some time developing freerdp for roda,
  but I am fine using mstsc to start with." So: Windows' own control first; a FreeRDP probe (build from source on D:,
  compare against a Hyper-V VM and another PC with repeated drops); later probably a FreeRDP client of Roda's own.
- 1951B folders of his own ("Work", "Home lab") for remote computers and VMs alike, each a submenu, made and filled by
  right-click.
- 1952A (6 Dec 2026, page roda-machines-roadmap): the roadmap text for 1930-1951 went into
  docs/ROADMAP.md exactly as shown: section 3l between 3k and 3m; 3h cards 1791 and 1792 now "straight after the
  first Machines menu (1944D)" and "after VirtualBox (1944D)"; in section 4 the 494 line ends "Feature desktops on
  virtual desktops come with it (1942A).", the VNC line names MarcusW.VncClient (MIT) and RemoteViewing (BSD), and two
  new lines: QEMU (1945A) and machines on other computers (1946A). Not committed yet.
- FreeRDP probe step 1 done 6 Dec 22:15: FreeRDP 3.34.1 built in a local freerdp-probe folder (wfreerdp, which
  FreeRDP now calls deprecated, and sdl-freerdp); one local patch to its SDL3 client; the PC blue-screened (0xEF, also
  on 5 Dec) during an all-core build, so builds run on 3 cores. Details in the plan file. Next: the targets (step 2).
- FreeRDP probe done 6 Dec (stopped by the owner after step 3, "stop here, put the choices on the page"). Target:
  a LAN test server (192.0.2.99) from the desktop PC. Results: roda-freerdp-probe\results.md. Windows' part all
  fine. Both FreeRDP clients connect, sign in, picture, keys, clipboard, sound ("seems to work"); faults, all in the
  client windows: full screen behind Windows' taskbar, black frames on resize and screen moves (Media Foundation,
  "experimental", is a suspect), poor own screens, a false "identification has changed" alarm on a first connection.
  wfreerdp felt better than the SDL client ("the latter seemed better than the middle one"). Drops made on the desktop PC
  itself do not count (every client ends the session at once); the reconnect black screen is still untested.
- Answers of 6 Dec 2026 after the probe (page roda-freerdp-next), all as recommended:
  2106 Keep as is: Windows' part in the first remote desktop window; Roda's own FreeRDP client a later step (1950A).
  2107A: that client is Roda's own window on FreeRDP's connection core: Roda draws, keeps the last picture while a new
  one is built, its own full screen over the taskbar, its own sign-in and certificate screens; no FreeRDP client ships.
  2108B: the build without Media Foundation is tried when Roda's FreeRDP client is built, with the drop test.
  2109A: the drop test then by pulling the desktop PC's network cable about 30 seconds per client.
  2110A: the local freerdp-probe build (4.6 GB), the .pem in AppData\Roaming\freerdp and the probe folder stay until the FreeRDP
  step starts.
  2111A: check both faults (SDL 3.4.22 build guard; the first-connection alarm) against FreeRDP's source and open issues
  and write the reports in a file; the owner posts them himself if he wants. Done 6 Dec:
  roda-freerdp-probe\freerdp-reports.md. The SDL guard is fixed on FreeRDP master (afaa5ee40d, 2 Dec);
  the certificate log messages are swapped in tls.c, still on master; posted at the owner's request on 6 Dec as
  https://github.com/FreeRDP/FreeRDP/issues/14509 (the dialogs are right, see FreeRDP #11943).
  Not in docs/ROADMAP.md (2106 keeps the plan as it stands).

Answers of 6 Dec 2026 on containers and the Linux desktop in WSL (VM-support thread; page roda-containers):
- Facts found: this PC has Docker Desktop 4.97 (its `docker-desktop` WSL distribution stopped), no Podman or Rancher
  Desktop, and WSL 3.0.5 with Windows' own container tool `C:\Program Files\WSL\wslc.exe` (WSL containers, public
  preview June 2026). Docker Desktop since 4.46 updates its components silently by default. Libraries: Docker.DotNet
  (MIT) for Docker and Podman; Microsoft's own C# interface for wslc.
- The owner's experiences: "I have had several uptime problems with docker desktop. It frequently installs 'updates', and
  crashes. podman didn't want to run at all on one installation, as I can remember."
- What he wants: "start, stop, logs and a shell in the Machines menu". Not in this pass: starting compose projects as a
  group, building or pulling images.
- His words: "terminals are also desktops"; "Seen in the light of a feature desktop, it should be no problem to offer
  backend/frontend of a docker container"; "desktop" is too much for a container, so a container has a front end (its
  web page or screen) and a back end (shell, logs, state). A click on a container opens it on a feature desktop
  (Machine kind, 1961C), starting it first if stopped (as 1931A).
- His words on the Linux desktop in WSL: "I think we can make a program that helps Roda install Linux desktop, that the
  user has to run." So a separate helper, run by the user, sets it up; Roda itself installs nothing (1944D).
- Rule-decided, no card: shell and logs in Windows Terminal (1811B), bash then sh; an engine or container that stops by
  itself is an alert (1936B); stop at once while starting (1931A); Kill asks first (1933A); no containers in RodaPE.
- 1953B Roda reads whatever is on the PC: wslc, Docker (Desktop or the plain engine in WSL) and Podman.
- 1954A a "Containers" section of its own in the Machines menu, after WSL; lines tagged with their engine when more
  than one is on the PC.
- 1955C running containers, with "Show stopped ones (n)"; a compose project's containers under the project's name.
- 1956A an engine that is not running shows as stopped, with "Start Docker Desktop" / "Start Podman".
- 1957A one action-centre alert the first time Roda finds Docker Desktop: it updates itself silently, where to turn
  that off, "Open Docker Desktop"; Roda changes nothing itself.
- 1958B containers in the menu straight after the first Machines menu, before VirtualBox and VMware (each one step
  back; changes the place 1944D gave VirtualBox). Front and back ends come with the feature desktops (step 3); the
  Linux desktop in WSL after Roda's own remote desktop window (step 2).
- 1959C the back end: a shell and the live logs side by side, plus a strip with CPU, memory, ports, uptime, Restart
  and Stop.
- 2100A (shown first as 2000A) a container with a front end shows the front end large, the back end in the strip; the layout button swaps.
- 2101B (shown as 2001B) the Linux desktop helper sets up a desktop in a distribution you have, or first makes a new one from
  Microsoft's WSL list (download size said before it starts); every command shown first, in a visible terminal; the
  Linux password typed by the user.
- 2102B (shown as 2002B) a WSL distribution opens as its whole Linux desktop where one is set up, in Roda's own remote desktop window;
  otherwise as a terminal desktop where its Linux programs (WSLg windows) open too.
- 2103C (shown as 2003C) a compose project together (front end large, a tile per back-end container, stopped ones with Start), and any
  of its containers on its own too.
- 2104B (shown as 2004B) the helper offers Xfce (default), KDE Plasma or MATE; GNOME maybe later.
- 2105A (page roda-containers-roadmap): the roadmap text went into docs/ROADMAP.md exactly as shown:
  section 3r after 3q; containers before VirtualBox in 3h card 1791 and in 3l's opening line and 1944D row; section
  4's Linux desktop line now covers Linux virtual machines only. Not committed yet.
- Numbers: the page first showed 2000-2004, which the wallpaper and first-run threads had already used (2000-2014),
  and the info-stamp page uses 2015-2025. Renumbered on 6 Dec: 2000-2004 of this page are 2100-2104.

Answers of 7 Dec 2026 on the first Machines menu (machines-menu thread, branch claude/machines-menu-20ee48):
- Answers of 7 Dec 2026 on the first Machines menu's open points (page roda-machines-build), all as
  recommended: 2112A his own folders at the top of the menu, above the sections. 2113A a coloured dot on every machine
  (green running, amber on its way, blue saved, grey off), a word only for starting, stopping, saving, saved, paused.
  2114A Roda keeps a small .rdp file per remote computer in its own folder (address, user name, no password) and opens
  that; one added from an .rdp file in Documents keeps opening that file. (10 Dec 2026, the owner's report: the file was
  named by the computer's id, so Remote Desktop Connection's title and taskbar button showed "ba042b8ada114...". It
  is now `<folder>\<id>\<name>.rdp`, named after the computer; a renamed computer's file and the old `<id>.rdp` move
  over with their settings. The same report: the menu did not show an open connection. A remote computer now gets the
  green dot and "connected" while an mstsc or ssh process on this PC is connected to it (read from their command lines;
  the remote computer is never probed), and a click on a connected Remote Desktop line brings its window to the front
  instead of opening a second mstsc, which would take over the session.) 2115A drop alerts for remote sessions wait for
  Roda's own remote desktop window (1942A step 2); in step 1 alerts cover virtual machines only. 2116A "New machine from
  a disk or disc..." is one small window with values to change (4 GB, 2 processors, Default Switch, generation 2 or 1
  for a .vhd, a new 128 GB growing disk for an .iso, Secure Boot Windows/Linux/Off), "Make and start" opens VMConnect.
  2117A a matching machine comes first in the search box and Enter connects to it; no match, Enter searches as before.
  2118A "Open its files" on each WSL distribution (\\wsl.localhost\name).
- Settled by rule, no card (7 Dec): stopping Windows Sandbox asks first, as Turn off does (1933A); stopping a machine
  that is still starting asks nothing (1931A); the Machines menu has a tick beside Places (1900B).
- Answers of 7 Dec 2026 in chat (machines-menu thread), on his question "Does the feature desktops really need
  "Programs" and some of the other options?": 2119A a feature desktop's screen gets a short bar: the Roda menu, the
  clock and the tray; Programs, Places and Machines go; its secondary bar stays (2142A, 2143). This changes "the menu
  bar stays the same on every desktop" in 2142A and "The menu bar stays" in 1964B. His words with it: "Machines is only
  supposed to show for the machines desktop". 2120 Keep as is: the Machines menu stays on the main desktop's bar too;
  when the machines desktop comes (1942A step 3) it also shows there, and on no other feature desktop. In
  docs/ROADMAP.md (row 1964B and section 3t) on his yes to the wording, 7 Dec. He added: "keep in mind that the
  feature desktops are coming fast".

Answers of 6 Dec 2026 on feature desktops (feature desktops thread local_4901ca22; page
roda-feature-desktops; code check and open-source survey in the shared session notes,
feature-desktops-survey.md). The owner's own ideas first, in his words: "I want one desktop that is dedicated to a certain
function or task, that no other windows can be placed on top of. For the media desktop, we want music, video, youtube,
stream sites, spotify etc. Consumption of media. We could also set up a hardware feature page with values from the
hardware tool [Ianitor's Hardware tool, ianitor-hardware.ps1] ... I just want it to fill one screen, either real or
virtual, and deny that screen to anyone else." Also: "The idea might be an embedded webpage" (Roda has no web engine;
WebView2 is on Windows 11, e.g. 158.0.4370.61), and "these small usb-attached vanity screens are especially well
sorted for a feature desktop like this" (card 1973).
- 1960C made from the screen (right-click its menu bar or desktop, "Make this screen a feature desktop", then the
  kind) and in Roda's settings, a "Feature desktops" page with the drawing of the screens (names, program lists, sound).
- 1961C four ready-made kinds (Media, Machine, Hardware, Web page) as starting points, their program lists can be
  changed, and "Your own..." makes any other.
- 1962A streaming sites go to the media desktop as site apps installed from Edge or Chrome (own window and app id);
  the browser's sign-ins and copy protection work as in the browser. No matching of browser tabs by title.
- 1963B another window opened on the feature screen moves to the screen last worked on; one dragged there jumps back
  to where the drag started. The feature program's own boxes are allowed; Windows' own pop-ups cannot be stopped.
- 1964B no app bar or action-centre strip on the feature screen; alerts show on the other screens. The menu bar stays
  (1938D).
- 1965A the feature desktop's programs as small icons on that screen's menu bar, after the kind's mark; click to bring
  one forward. Works for every kind.
- 1966D a web page kind in Roda's own window with WebView2 (not in RodaPE), and a browser in kiosk or app mode as the
  one program where his own sign-ins and extensions matter. No CefSharp.
- 1967B the hardware page is Roda's own, built in C# from Ianitor's Hardware tool (MIT, his): the ACPI thermal zones
  without a driver, LibreHardwareMonitorLib (MPL-2.0) with PawnIO for the detailed sensors, the driver installed only
  with a button (as Ianitor 199A), read through a small helper with administrator rights (to be proven first; the same
  helper can give the action centre a real CPU temperature, 1770). A shared sensor part with Ianitor not decided.
- 1968A the hardware page shows tiles of values he picks: a big number, a small graph of the last minutes, a colour as
  a limit comes near.
- 1969B screen unplugged: media is paused through Windows' media controls and its windows minimised; other kinds move
  to the main screen as normal windows. All go back when the screen returns (known by the monitor's own id); media
  stays paused.
- 1970 Keep as is: do not disturb turns on by itself only for true full screen ("Hide Roda's bars here" or a
  program's own full screen), not because media plays.
- 1971B a sound device per feature desktop is a Later line on the roadmap; until then Windows' own per-program setting
  in the Volume mixer.
- 1972A never the last free screen; a one-screen PC waits for the virtual-desktop kind (1942A step 4).
- 1973C small USB screens: those Windows sees as a monitor (USB-C or DisplayLink screens, 8.8-inch bar screens) take
  feature desktops now, with pages that fit small and odd shapes (480 x 320, 1920 x 480); the serial sensor panels
  (Turing Smart Screen and the like: a USB serial port, Roda draws its own page and sends the picture, one driver of
  Roda's own per panel model; turing-smart-screen-python is GPL-3, ideas only) are a Later line on the roadmap.
  the owner: "i have never used the serial panels. late, late roadmap" - so the serial panels go at the very end of
  section 4 (Later), behind everything else there.
- 1974A the roadmap text for 1960-1973 (page roda-feature-desktops-roadmap) went into docs/ROADMAP.md
  exactly as shown: section 3m after 3k (3l, the Machines menu, 1952, goes between them when it lands), a sound-device
  line in section 4 after the VNC line, and the serial USB panels as the last line of section 4.
- New idea after 1974A (6 Dec), the owner: "Claude or other AI is also a definite feature desktop". So an AI kind joins
  Media, Machine, Hardware and Web page. Asked for his ideas, he answered: "I believe this is one area where you tell
  me - how could we build a feature desktop to best exploit what claude is capable of for a power user?" Then, while
  the page was made: "adding "send to AI" to the screengrabber or a similar mechanism sounds very smart", and "keep
  also in mind that other users might prefer other clients than claude (Shocking, I know), so we have to have a
  template that can also work with other clients". Rules kept on the page: any AI client, through a client profile;
  Roda never holds an AI account, password or API key and sends nothing to any AI by itself (it puts things into the
  AI's window, you press send); nothing invisible (what Roda writes is shown first); developer tools (1804A) and
  Roda.Mcp (1805A) unchanged. Answers of 6 Dec (page roda-ai-desktop), all as recommended:
- 1975B the AI kind's ready-made list holds any AI: Claude first (the Claude app, claude.ai as a site app, Claude Code
  in a terminal), ChatGPT, Copilot, Gemini (apps or site apps), LM Studio, Ollama's app, terminals running an AI tool.
- 1976D on the AI screen, a grid (equal tiles) or one large session with the others in a strip (click one to swap),
  picked per AI desktop with a button on its menu bar.
- 1977A session states (working, waiting for you, done) as icons on the menu bar of every screen (name on hover, a
  click brings the session forward on the AI screen); "waiting for you" also an action-centre alert. Reported by the
  client's own hooks (Claude Code hooks, Codex CLI's notify) through one Roda command; clients without hooks show no
  state. Roda listens only for these state messages, not the whole developer channel.
- 1978C a "Connect" button per client in Roda's settings ("Connect Claude Code") that shows the exact change to the
  client's settings file first, keeps a copy of the file as it was, adds only its own lines, and "Disconnect" takes
  them out; plus the lines shown with a Copy button for doing it by hand.
- 1979A a "Send to AI" submenu in the screen grabber's camera menu (Crop an area, Window in front, Whole screen), and
  a key of its own for "crop and send". The owner: "Does the AI know which thread these should belong to?" Answered in
  chat: no, Roda picks the window; it could guess the thread from the session's project folder (from the hooks) and
  the grabbed window's title. 1986A (he wrote "1979a"): the best guess comes first in the Shift list, marked "matches
  the window you grabbed"; Roda never sends there by itself.
- 1980C "Send to AI" on the right-click menu of files in Places, the desktop and the app bar, and dropping files,
  pictures or text on the AI screen or its mark on a menu bar sends them to the session in front.
- 1981C a send lands in the session in front on the AI screen (without an AI desktop: the AI window used last); with
  Shift held, a list of open sessions to pick from. Apps get a pasted picture; terminal tools get a file's path (the
  picture saved first in a folder shown in Roda's settings); the client profile says which.
- 1982C an MCP server of Roda's for users (any MCP client): reading first (open windows and screens, action-centre
  alerts, hardware readings, what is playing; never the clipboard or what is inside windows; the settings warn that
  window titles can hold private things); later tools that act (open a program, move or bring forward a window, post
  an alert), each off until ticked.
- 1983A a Later line: an agent with computer use working inside a VM, Windows Sandbox or WSL, shown on the AI screen
  through Roda's own remote desktop window, where he can take over; after that window (1942A step 2).
- 1984B order: session states (1977, 1978) and "Send to AI" (1979-1981) now, before the Machines menu (they need no
  feature desktop); the AI screen itself (1975, 1976) with the feature desktops in step 3; the MCP server after that.
- 1985C the client profile, one small file per client in Roda's folder: name, how its windows are recognised (program
  file or app id), whether it takes a pasted picture or a file path, how it reports state (its hook file and lines, or
  none). Roda ships profiles for Claude Code, the Claude app, ChatGPT, Copilot, Gemini, Codex CLI, Gemini CLI, LM
  Studio and Ollama's app; the profile format and the state command (for example `Roda.exe /ai-state <session>
  waiting`) are written up in the repository so anyone can add a client.
- Then the owner: "I think the mockup for the feature desktop might defined how the template for the other feature
  desktops might look. I think it will work well with the media desktop, for instance", and "note that a small,
  important bit of the feature desktop, is to consolidate resources, so ideally, the feature desktop is cheaper to run,
  resource-wise than all the similar programs together." Answers of 6 Dec (page roda-desktop-template),
  all as recommended:
- 1987A every kind gets the AI desktop's three layouts (one in front, grid, one large with a strip) and the same layout
  button on its menu bar; defaults: one in front for a machine and a web page, one large with a strip for media and
  AI, a grid for hardware. This changes 1939C: "the one in front fills it" is now one of three layouts.
- 1988A one profile format for every kind (the client profile of 1985C): which windows, what it takes when something
  is sent, how it reports its state; each kind's list (1961C) is a list of profiles, and anyone can add one.
- 1989A every kind shows its state on its icon on the menu bar of every screen (AI: working, waiting, done; media:
  playing or paused with the title, from Windows' media controls; machines: starting, running, off; hardware: a
  reading near its limit), details on hover, a click brings it forward on its feature screen. Brings part of 893 (now
  playing) forward.
- 1990A "Send to" with every kind that can take the thing (files, links, dropped text), on right-click menus and by
  dropping on a feature screen or its icon; the profile says which program takes it. Screen-grabber pictures still go
  to AI only.
- 1991B a feature desktop costs less than its programs side by side: programs behind or in the strip in Windows'
  efficiency mode (low priority and power, never frozen; full speed when brought forward); one WebView2 engine for all
  of Roda's web pages, and media sites as site apps of one browser; one media player sounding at a time (others paused
  through Windows' media controls); one sensor helper for the hardware page and the action centre; the desktop's
  memory and processor use, its programs added up, shown on hover over its mark. The ready-made lists do not prefer
  lighter apps over desktop apps (1991C not chosen).
- Roadmap wording for 1975-1991 (page roda-feature-desktops-roadmap-2; feature desktops thread, second
  thread after the rollover). Answers of 6 Dec 2026, all as recommended, put into docs/ROADMAP.md exactly as shown:
- 1992A a new section 3n after 3m, "Decided Yes: the AI desktop and one template for every kind (cards 1975-1991)",
  with the rules of the AI desktop and the order of 1984B up front. 1939C's change (the one in front is one of three
  layouts) is said in its 1987A row, since 1939C sits in section 3l, which waits for 1952 (VM-support thread told).
- 1993A section 3m: the opening line gets "an AI"; 1961C says five kinds (with AI, 1975B); 1965A adds that each kind's
  icon also shows on every screen's menu bar with its state (1989A).
- 1994A section 4: two lines after the sound-device line, an AI agent working inside a machine (1983A) and the acting
  tools of Roda's MCP server for users (1982C); "893 now playing and media keys" becomes "893 media keys (now playing
  came forward with 1989A)". The serial USB panels stay the last line.
- The VM-support thread (local_adae0a0a) was told on 6 Dec that 1984B puts session states and "Send to AI" before the
  Machines menu in the order of 1942A.


Answers of 7 Dec 2026 on the media desktop (media desktop thread, branch claude/media-desktop-22c3b6; page
roda-media-desktop). Never ask these again:
- 2150B the ready-made Media list is a fixed list of names, the same on every PC; ones not installed are greyed, with
  no button to get them. The owner: "there is almost nothing installed on this laptop, so it will only be a first draft.
  You can do A to get inspiration, but we are going to end up with B."
- 2151A a program on the media list always opens on the media screen, wherever it was started; the screen you were on
  keeps the focus.
- 2152B only running programs show as icons. The owner: "I would rather have a new bar beneath for each feature desktop,
  not to crowd the normal one." So the programs' icons (1965A) go on a second bar of the feature desktop's own, under
  the menu bar on its screen, not on the menu bar itself.
- 2153B in "one large with the others in a strip", the strip runs down the right side, a sixth of the width.
- 2154A while a media desktop exists, its mark takes the Now Playing item's place (1927A): the title, and on click
  previous / play-pause / next, "Bring the media screen forward" and the memory and CPU line.
- 2155A "one player sounding at a time" covers only the media screen's own programs.
- 2156A site apps live in the default browser if it is Edge or Chrome, otherwise Edge; Roda opens the site there and
  shows the clicks that install it, then picks it up.
- The owner's ruling of 7 Dec in thread A (card 2130 and chat): "I don't want any of the feature desktop icons to take up
  top bar space at all. They can have a secondary top bar, but I want to keep the top bar as unison as possible over
  all the desktops", and "we need one drop-down menu per feature desktop". So 1965A's icons and 1989A's marks (media's
  playing or paused included) go on the secondary bar, not the menu bar; this overrides the part of 2154A that put the
  media mark on the menu bar. When and where the secondary bar shows: thread A's cards 2142 and 2143, answered 7 Dec
  (relayed by thread A): 2142A the secondary bar is always there while it has anything in it, with its height from the
  screen ("remember this is for the dedicated feature desktop. it makes no sense to hide it"); 2143 "All the feature
  desktops": every feature desktop's screen gets one, ordinary screens none.
- The owner, 7 Dec (relayed by thread A): the AI desktop is built now (thread local_79761204, branch
  claude/ai-states-1108e5), and media and AI are built "a little bit in paralell, to see if the implementations
  differ, and then do a best-of-breed comparison later": each keeps its own feature-desktop base (screen, secondary bar,
  layout button). Reusing thread A's client-profile format is still fine.
- The owner approved the drawing of the media desktop's bar (roda-media-desktop\second-bar.html) on 7 Dec:
  "Looks right, build it like the drawing".
- 2157A nothing is started when Roda starts; the media screen shows its wallpaper and one line. The owner: "we have to
  make a new feature wallpaper for this."

Answers of 7 Dec 2026 on apps and modules for feature desktops (media desktop thread; page
roda-media-desktop\apps.html). The owner's question: "Do we want web-only apps, do we want stuff that can
be embedded, or can we write them ourselves? Should the feature desktops be modular, so users can install them one by
one? and documented by a standard, if other people want to build one?" Never ask these again:
- 2158C other people's apps first (desktop programs and site apps); Roda's own code only where nothing good exists or
  where it clearly saves resources: the Hardware and Web page kinds' own pages as decided, and a player of Roda's own
  for local music and video later. The owner: "We can use the Pluteus player for a test case here. It is pretty good."
  (Pluteus: his own server, MIT, with a web player for music, audiobooks and video.)
- 2159A keep as is: Roda places and guards the programs' own windows; it never adopts another program's window into a
  frame of its own.
- 2160C data modules now, code later: Roda's own kinds stay built in, each switched on or off in Settings; a kind made
  only of data, and any profile, can be added from a file. Code plug-ins wait until Media and AI are built and
  compared, and then run in a separate process, so a broken one cannot take Roda down (source for later: GyroShell's
  plug-in loader, BSD-3, 910).
- 2161B the written standard covers the profile format and a kind file (name, icon, default layout, list of profiles,
  which of Roda's states it shows), with a version number in every file. Public wording only with his yes.
- Roadmap wording for 2150-2162 (roda-media-desktop\roadmap-draft.md) approved 7 Dec ("yes, put it in
  as written"): a status line and twelve rows in section 3m. 2154A is left out until its Now Playing point is settled.
- 2154, 7 Dec in chat: first A ("I think now playing is fine"), then at once changed by the owner: "I do not want 'now
  playing' on the screens where the content is not shown." So Now Playing (1927A) shows only on the screen where the
  playing program's window is; with a media desktop, only on the media screen. A minimised window still belongs to the
  screen it comes back on (the owner: "if the window is minimized, it still belongs to a screen, right?"; Roda reads the
  window's restore place). A player with no window at all (closed to the tray, sound in the background): the owner, "The
  idea is that the media desktop will take the place of those things. So in theory, we will never have such a player."
  So such a player counts as the media screen's; without a media desktop it falls back to the main screen. The part of 2154A that put the media mark on the menu bar in
  Now Playing's place is void (the owner's ruling of 7 Dec). The top-bar thread (1927A) must be told once confirmed.
- 2162A kinds and profiles from others come as files, added in Settings or dropped in Roda's folder; Roda shows what one
  will do and asks first. No catalogue yet.

Answers of 7 Dec 2026 on virtual desktops (virtual-desktops thread, branch claude/virtual-desktops-adb49c; page
roda-virtual-desktops), all nine as recommended. The owner's request: "missing virtual desktop function".
Found first: Roda had no virtual-desktop code; the app bar and RodaBar skipped cloaked windows, so they showed only the
current desktop's windows by accident. Never ask these again:
- 2195A the first build is the base: Roda follows Windows' desktops (current, list, names), the icon and name on the
  menu bar with the desktop list, the app bar's "this desktop only" with "Show all desktops", the desktop icon beside
  each program in the app bar, moving windows and "on every desktop", the keys, feature screens kept on every desktop.
  Later builds: pins per desktop (1844B, 1846A), wallpaper per desktop (1852A), machines' own desktops (1849A), feature
  desktops on a virtual desktop.
- 2196A Roda's own C# code on Windows' undocumented desktop interface, one table per Windows build (layout as kept by
  the MIT project VirtualDesktopAccessor), tried on build 26200; on a build Roda does not know, it falls back to the
  published part (registry for the list and names, Win+Ctrl+arrow for switching) and says so in Settings.
- 2197B the desktop list: icon, name, how many windows; a click goes there; New desktop, Rename this desktop..., Close
  this desktop (asks first when windows are on it), Task View. The mouse wheel over the menu-bar icon goes to the
  next or previous desktop.
- 2198B the Keys list gets "Desktop list", "Go to desktop 1-9" and "Move the window to the next / previous desktop";
  all Off except the move pair, on Win+Ctrl+Shift+Right / Left.
- 2199A RodaBar follows Windows' own "show windows from this desktop only / all desktops" setting; a window from
  another desktop gets the small desktop icon, and a click goes to that desktop.
- 2200A "Show this window on every desktop" and "Show <program> on every desktop" on the app bar's right-click and in
  the window menu (1925A); such a program gets an "all" mark in place of the desktop icon.
- 2201A "Move to desktop" on the app bar's right-click (each other desktop and "New desktop"); no dragging.
- 2202A a feature screen stays the same on every desktop: its programs are shown on every desktop, given back when the
  screen stops being a feature desktop or Roda ends. The AI desktop thread gets the same rule.
- 2203A a program that always opens on one desktop: a Later line on the roadmap (wording needs his yes).

Answers of 7-8 Dec 2026 on per-screen desktops (per-screen-desktops thread, branch claude/per-screen-desktops-2ab96a;
the page and a survey of komorebi, GlazeWM, FancyWM, Dexpot, i3/sway, bspwm, xmonad, Hyprland, KDE 6.7, GNOME and
macOS stayed on the owner's PC). The owner, 7 Dec: "I expect each desktop to get its own number";
"We have four screens. Only 1 of them is desktop 1 - the master"; the wheel on a screen's bar changes only that screen.
Settled before the page (his words, 7 Dec): "the master screen can never be a feature desktop. Numbers should be unique.
Windows own desktops are reserved the first numbers. We have four real desktops here, those are 1-4."; "I don't see why
we cannot open machines on the master desktop."; "I think we need a dropdown list from the virtual desktop icon, at
least if we have a number of desktops to chose from". This changes 494 and 2195A (all screens follow Windows' desktops),
1942A step 4, 1972A, 2197B, 2198B and 2202A as below. Never ask these again:
- 2340A the real desktops 1-4 are each screen's ordinary desktop: the master's is 1, the other screens 2-4; machine,
  feature and extra ordinary desktops get the numbers after them.
- 2341C screens 2-4 are numbered by place (top row first, left to right, then the next row), kept by the monitor's own
  id, and can be changed in Settings on a drawing of the screens (as 1905C). Example: DISPLAY1 2, DISPLAY3 3, DISPLAY4 4.
- 2342A a new desktop gets the lowest free number and keeps it while it exists; a feature desktop keeps it across
  restarts.
- 2343A, with the owner's note: "'desktops made on it' ? You need to be able to select all feature desktops + virtual
  desktops, unless you are master screen, in which case you do not get to choose feature desktop, but can still
  select virtual desktops". So a screen is not limited to desktops made on it: every screen can pick every virtual
  desktop, and every screen but the master can pick every feature desktop.
- 2355C (asked in chat, 8 Dec: a screen picks a desktop another screen is showing) a desktop shown on another screen
  is greyed out in the list and skipped by the wheel until that screen lets it go; no swapping, no taking it over.
- 2344A Windows' own desktops are the master's row (the first build's list, keys, Task View and app-bar marks work on
  the master); screens 2-4 use Roda's own desktops, their windows kept on every Windows desktop (as 2202A does).
- 2345C Roda hides a desktop's windows by cloaking; on a Windows build Roda does not know, by minimizing, with a line in
  Settings saying so.
- 2346A a new window opens on its screen's current desktop when that is an ordinary one; on a machine or feature
  desktop it goes to the master's current desktop.
- 2347A a window dragged to another screen joins the desktop that screen shows.
- 2348A an unplugged screen's ordinary windows join the master's current desktop; its machine and feature desktops wait
  with their numbers until it is back (as 1969B); a running machine stays in the Machines menu.
- 2349B the dropdown list on a screen's bar: this screen's desktops first, then the other screens', each under its
  screen; a click on another screen's desktop shows it there.
- 2350B next / previous desktop and moving the window act on the screen of the window in front.
- 2351A any screen may have extra ordinary desktops ("New desktop on this screen").
- 2352A feature desktops are desktops in a row; a screen may hold several; the short bar and the missing app bar
  follow the desktop shown, not the screen; media keeps playing when stepped away from. Built for the main screen;
  for the other screens dropped by the owner on 30 Dec 2026, since rooms open in windows now (2531A).
- 2353A on a one-screen PC the master's row may hold feature desktops; Desktop 1 itself stays ordinary.
- 2354C a machine's desktop opens on the screen whose bar it was opened from (the master too), and a machine given a
  screen in Settings always opens there.

### Virtual desktops, first build (7 Dec 2026, branch claude/virtual-desktops-adb49c, commit 9522be6, pushed, not in main)

- `src/Roda.VirtualDesktops` (+ `Roda.VirtualDesktops.Tests`, 11 tests): `Interop.cs` (the COM layout for builds
  26100+, MIT notice for VirtualDesktopAccessor), `Backends.cs` (`InternalBackend` checks itself against the registry
  and throws on a mismatch; `PublicBackend` = registry + Win+Ctrl+arrow), `DesktopService` (300 ms poll, `Changed`,
  switch/new/rename/close, move, every desktop, `GoToWindow`), `DesktopIcon` (circle, line, triangle, square...; "all").
- Menu bar: `DesktopMenu.cs` + `MenuBar.Desktops.cs` (the item after Settings/Machines/About; wheel; the keys).
- App bar: "This desktop" / "Show all desktops" row (`AppBarAllDesktops`), desktop marks, right-click "Move to
  desktop" and the two "on every desktop" items (`AppBarPanel.Desktops.cs`); cloaked windows on other desktops kept.
- RodaBar: `RodaBar.Desktops.cs` follows `VirtualDesktopTaskbarFilter`; marks and goes to other desktops' windows.
- Feature desktops: `FeatureDesktopHost.EveryDesktop.cs` (2202A), given back on stop and exit.
- Settings: the "Desktop" menu-bar tick with the reach line; three key rows. Control channel: `/ctl desktops ...`.
- Everything is under `#if !RODAPE`. The 1925A window menu exists since 10 Dec 2026 (FrontProgramMenu: restore/maximise, minimise, move to screen, move to desktop, close). Its two "on every desktop" lines (the window-menu half of 2200A, the UX review's W3) were added on 11 Dec 2026: "Show this window on every desktop" and "Show <program> on every desktop", ticked when on. They come from `EveryDesktopLines` in Roda.VirtualDesktops, through `DesktopMenuLines`, the same code the window bar's right-click menu uses (since 2596A; the program panel no longer lists open programs), so the two menus cannot drift apart. Nothing from 2200A is left unbuilt.
- Tried live on build 26200 (reach Full): new desktop, rename, move a window to it, the app bar's "this desktop" and
  "all desktops" lists with marks, the desktop list, close desktop. Switching and the keys were not tried live.

Answers of 7 Dec 2026 on the screen grabber's clipboard and keys (screen-capture thread, branch
claude/screen-capture-681bd7; page roda-screen-capture). The owner's request: "missing screen capture to
clipboard". Found first: Roda's grabber (3d) copies, but on Windows 11's default "Use the Print screen key to open screen
capture", RegisterHotKey for Print Screen succeeds and the key never arrives (the Snipping Tool opens); Alt and
Ctrl+Print Screen do arrive; Win+Shift+S cannot be registered; a low-level keyboard hook that swallows the key keeps
the Snipping Tool closed. The owner on the page's framing: "the ask is that Roda takes printscreen when roda is running,
not when it is not." His words before the page: "default behaviour should really be to put the screengrab into the
clipboard", and "Roadmap - feature wishlist - video capture. I guess that also contains audio capture at some point".
At his request the Snipping Tool (Microsoft.ScreenSketch) was uninstalled for the test account (7 Dec); the copy
provisioned for new accounts needs administrator rights and was left.
- Copy only is the default after a grab (his word; replaces 922C's "save and copy" default).
- 2215A Roda's key watcher (a low-level keyboard hook on its own thread) catches Print Screen first while the grabber's
  tick is on; Windows' setting is not touched. 2216A it takes Win+Shift+S too (crop). 2217A "All screens" in the camera
  menu and Ctrl+Shift+Print Screen. 2218B after a copy-only grab, a small picture in the bottom-right corner for 5 s
  with "Save...". 2219A every install with "save and copy" moves to copy only once. 2220B RodaPE keeps save and copy.
  2221B two Later lines in docs/ROADMAP.md, as shown on the page.
- Rule-decided (1906A): without the key watcher, Roda reads Windows' Print Screen setting and lists Print Screen as
  taken instead of believing it holds it.
- Built 7 Dec (not committed): `GrabKeyWatcher` (hook on its own thread; acts only on Print Screen and S; a dummy key
  after Win+Shift+S so Start does not open), `GrabKind.AllScreens`, `CornerPicture`, `GrabLogic.KeyToGrab`,
  `MovedToCopyOnly`, `CornerFor`, `FitInside` (+ tests), setting `ScreenGrabCopyOnlyMoved`,
  `HotKey.HoldWithoutRegistering` (so the keys still show in "What is where"). RodaPE registers the keys as before.
  Tried live 7 Dec on a test PC beside Explorer (Snipping Tool uninstalled): the stored "save and copy" became copy only
  at start; Ctrl+Print Screen copied the screen and showed the corner picture (roda-screen-capture\
  live-corner.png); Print Screen and Win+Shift+S each opened the crop picker in front (the owner cropped with it), Esc
  closed it, Start did not open; Ctrl+Shift+Print Screen copied all screens. Not tried: Alt+Print Screen with the
  watcher, "Save..." in the corner picture, RodaPE, Roda as the shell.

Answers of 7 Dec 2026 on the games desktop (gaming thread, branch claude/gaming-desktop-2c15f6; page
roda-gaming). The owner's request: "feature screen gaming (read steam)". A sixth kind, "games". Roda never
signs in to Steam, holds no Steam password or key and uses no Steam web service: it reads Steam's files on the PC and
starts games through steam:// links. Never ask these again:
- 2235C installed games now; games owned but not installed a Later line (their names are in Steam's binary
  appinfo.vdf, whose layout Steam changes).
- 2236B Steam now; Epic, GOG and Xbox one Later line, each shown only when that launcher is on the PC. The owner: "Also
  keep emulators in mind."
- 2237B the selected game's backdrop large with its logo, wide pictures in a row under it.
- 2238C last played first, with "Sort" in the Games menu (last played, name, play time, size), kept.
- 2239A the library is the screen's background, under everything, between the bars.
- 2240B one click selects and shows the game's line (last played, play time, size, Play, Open its folder, Store page,
  Properties in Steam); Play, a double click or Enter starts it; the same on right-click.
- 2241A Steam is on the Games list: its windows open on the games screen.
- 2242B programs inside a Steam library folder, plus the non-Steam games added in Steam (shortcuts.vdf).
- 2243C Roda moves a game's window to the games screen when it opens, leaves exclusive full-screen games alone, and
  the first time one opens elsewhere in exclusive full screen, an alert says to pick the screen in the game's options.
- 2244A games keep their own size and frame; the layouts place Steam's windows and the rest, never a game.
- 2245B the two bars on the games screen step aside while a game is in front, back when the library is in front or
  the pointer rests at the top edge.
- 2246B games never get efficiency mode; Steam's windows and other programs there do.
- 2247B the games bar: the Games menu, the running game with how long it has run, a game Steam is downloading or
  updating with its percent, the layout buttons.
- 2248A pictures from Steam's local cache only; a drawn card with the name when there is none.
- 2249A mouse and keyboard first; "Open Big Picture" in the Games menu; a controller for Roda's library a Later line.
- 2250A the kind is called "Games".
Build status (7 Dec 2026, built on main, not on media slice 3): `FeatureKinds.Games`; `Games/Vdf.cs` (Steam's text
and binary key-value files), `Games/SteamLibrary.cs` (libraries, manifests, play time of the account last signed in,
non-Steam games, cached pictures, sort, download percent; 13 tests with a made-up Steam folder in a temp directory),
`Games/GameLibraryWindow.cs` (the library, kept just above the desktop in the z-order), `FeatureDesktopHost.Games.cs`
(reading Steam every 3 s while a games desktop exists, steam:// links, MoveGame, the one-time alert, the bars stepping
aside), `ScreenRoles.BarsAside` (the menu bar hides itself; its place stays reserved). Tried live 7 Dec on the LEN
T34w-20: the library shows as on the page (roda-gaming\live\games-library.png). Not tried: starting a
game, the bars stepping aside, the bar's running time and percent, Steam's windows, the alert (the owner: at home).
Merged with main 7 Dec (Norwegian, Machines, media slice 3, screen capture): Games is in `AllKinds`/`IsBuilt`, so the
Settings page and the desktop's right-click offer it; a games screen gets its library, not the feature wallpaper; the
games texts are in texts.json (nb_NO: spillskjermen's words, "Spill", "Sist spilt {0}" and so on; the facts line is
one run per fact so AutoTranslate finds each).

## The media feature desktop, first slice (built 7 Dec 2026, branch claude/media-desktop-22c3b6)

Project `src/Roda.FeatureDesktops` (+ `Roda.FeatureDesktops.Tests`, 19 tests), started by
`MenuBarExtensionsShellExtension.StartFeatureDesktops` behind `#if !RODAPE`. Built in parallel with the AI desktop on
purpose (the owner, 7 Dec), so it has its own base.

- `FeatureDesktopSet` (saved as JSON in the `FeatureDesktops` setting): one per monitor, kept by the monitor's own id
  (its device interface path, `EnumDisplayDevices` with `EDD_GET_DEVICE_INTERFACE_NAME`), never the last free screen.
- `Layouts`: the three layouts; the strip down the right side, a sixth wide, 16:9 tiles (2153B).
- `WindowRule` + the guard in `FeatureDesktopHost` (WinEvent hooks: show, move-size start/end, foreground): a stranger
  opening on the feature screen goes to the screen last worked on, one dragged there goes back (1963B); a program on
  the list opens on the feature screen (2151A).
- `FeatureBar`: the secondary bar drawn as in roda-media-desktop\second-bar.html (an app bar under the
  menu bar; "Media ▾" menu, running programs including minimised ones, layout buttons, the hide tick).
- `ScreenRoles` (in Roda.ActionCentre): tells the edge strips which screens are feature screens (no strip there, 1964B)
  and adds "Make this screen a feature desktop" to the menu bar's right-click menu (1960C).
- `KindPrograms`: the draft Media list (roda-media-desktop\media-list-draft.md), in code until thread
  A's client profiles (Roda.Ai, kind "media", MediaClients\ folder) are merged.
- `OnePlayer`: the rule for 2155A, and which player a program is (the media controls name a desktop player by its
  file name, a Store player by its app id).

Second slice (7 Dec 2026, same branch, tried live the same day; see below the list):
- `FeatureDesktopHost.Frames.cs` (1938D): the programs laid out on a feature screen lose WS_CAPTION and WS_THICKFRAME;
  Roda gives back only those two bits when a window leaves the screen, the screen stops being a feature desktop or is
  unplugged, and when Roda stops. Store apps (ApplicationFrameWindow) and programs that draw their own frame (Spotify,
  browsers) are left alone. If Roda crashes, the windows stay frameless until the program restarts.
- `FeatureDesktopHost.Efficiency.cs` (1991B): programs not seen (behind the one in front in Front, in the strip in
  One large with a strip; none in the grid) get Task Manager's efficiency mode (idle priority and EcoQoS), full speed
  back when they come forward, leave, or Roda stops. Programs run as administrator are left as they are.
- `MediaSessions.cs`: Windows' media controls through raw COM (RoGetActivationFactory and vtable slots from
  Windows.Media.winmd) instead of the Windows 10 target framework, which adds Microsoft.Windows.SDK.NET.dll (25 MB; the
  release is 162 MB) to Roda and RodaPE for a handful of calls. Reads once a second on its own thread, only while a media
  desktop is set up. Checked against the SDK's own reading with a silent test player: same app id, title, artist and
  state, and the pause works. AIMP does not report to Windows' media controls, so it gets no title and is never paused.
- `FeatureDesktopHost.Media.cs`: the bar shows "▶ Artist - Title" (or ⏸ when paused) of a player whose window is on
  that screen, minimised included; no title on any other screen. When a media-screen player starts, the other playing
  media-screen players are paused (2155A); players elsewhere are left alone. On unplug, the screen's players are
  paused before their windows are minimised (1969B).
- Short menu bar on a feature screen (2119A, relayed 7 Dec from the Machines thread, on main as 4071113): the menu bar
  there keeps the Roda menu, the clock and the tray; Programs, Places (About in RodaPE) and the stacks are hidden, and
  come back when the screen stops being a feature desktop (`ScreenRoles.Changed`). `MenuBar.Items.cs` IsFeatureBar.
  This branch has no Machines menu; when the Machines work is merged, that menu follows 2120 (main desktop's bar and
  the machines desktop only). 2164A (7 Dec): a feature screen always gets its short menu bar, also with "menu bar
  on all screens" off; `MenuBarWindowService.Wanted` adds it and `ScreenRoles.Changed` opens or closes it. A menu
  bar that opens after the feature bar would dock under it, so the feature bars dock again after it
  (`ScreenRoles.RedockFeatureBars`, `FeatureDesktopHost.RedockBars`). Tried live at 11:40 with "menu bar on all
  screens" off: the short bar on top, the media bar under it (live-2164A.png). The hotkeys for the Roda and Programs
  menus still go to the main screen's bar (the first window).

Second slice tried live on 7 Dec (10:40-10:45, a second screen as the media desktop, menu bar on all screens on). Test
players: a small silent WinForms player (roda-media-desktop\test-player) built as mpv.exe and copied as
vlc.exe, so Roda takes them for players on the Media list. Seen: the short menu bar (Roda; tray and clock); the players
moved there without title bar or edges; the bar showed "▶ Test player - Silence mpv", then vlc's title; starting vlc
paused mpv while a Chrome video on the main screen kept playing; mpv (large) at normal priority, vlc (strip) at idle.
Two faults found and fixed in the same test:
- Roda's exit never calls the extensions' Stop (`ExtensionService.Stop` has no caller anywhere), so the frames and the
  full speed were not given back when Roda quit. The host now does that on `Application.Exit` (`OnAppExit`). Checked:
  after quit both players had their frames and normal priority again. The missing `ExtensionService.Stop` call is older
  than this branch and touches every extension; it is left as it is here.
- A new player is heard in Windows' media controls before its window is moved to the media screen, so it was not "on
  the media screen" at its first reading and nothing was paused (it happened in the second round). "Started" now means
  playing on the media screen and not before; checked in a third round (vlc paused mpv).
Not tried: the pause on unplug (needs the cable pulled). The test also showed that the player that just started landed in
the strip, so the one sounding was the one on efficiency mode. The owner's answer, 2163A (7 Dec): the player that just
started takes the large place (in Front it is raised to the front), and the paused one goes to the strip. Built
(`PlayerToLarge` in `FeatureDesktopHost.Media.cs`; no focus taken, a minimised player stays minimised). Tried live at 11:13:
vlc started, took the large place at normal priority, mpv was paused and went to the strip at idle (live-2163A.png). Pictures: live-media-screen.png, live-short-bar-left.png,
live-short-bar-right.png in roda-media-desktop.

Tried live on 7 Dec on the owner's laptop (second screen as the media desktop): the bar shows; no app-bar or
action-centre strip there; AIMP on the bar, a click restores it into the large place; a window opened on the screen was
moved to the main screen; the owner dragged Notepad there himself and it "popped right back". Pictures in
roda-media-desktop (test-bar-left.png, test-bar-right.png, test-media-screen.png). Settings put back
afterwards (Developer tools off, no feature desktop).

Not built yet: memory and CPU on hover; site apps (need the window's app id and the profiles); the Settings page with the drawing of the screens
(1960C); the desktop's right-click entry. Found in the test: a screen with no menu bar (menu bar on all screens off)
has no place to right-click, so on this laptop the second screen can only be made a feature desktop from the desktop's
right-click or the Settings page, neither built yet. Windows already on the screen when Roda starts are not moved.

### Third slice (7 Dec 2026, branch claude/media-desktop-slice3-e504f5)

Decision page roda-media-slice3\index.html; the owner's answers, 7 Dec: 2165A 2166A 2167B 2168A 2169A
2190B 2191A 2192A 2193A 2194B (all as recommended).
- 2165A, 2166A: a "Feature desktops" tab in Roda Settings after Desktop (`FeatureDesktopsPage` in Roda.FeatureDesktops,
  added in code by `SettingsFeatureDesktopsPanel.cs`, not in RodaPE): the screens drawn to scale as they stand, click
  one, then its tick, kind (others greyed "(later)"), layout, "Hide them here" and the Media list (installed ones
  bright, others greyed, 2150B). Changes take effect at once. The main screen and a last free screen cannot be ticked
  and say why (`FeatureDesktopSet.WhyNot`; the main-screen rule is new and holds for the menu bar's entry too).
- 2167B: "Make this screen a feature desktop..." on Roda's desktop menu, at the bottom by Display settings and
  Personalise; Windows' menu has no submenus of ours, so the kinds open in Roda's menu after the click, for the screen
  the menu was opened on. 2168A: nothing added to Windows' own desktop menu. The desktop reaches the feature desktops
  through `Roda.Common.FeatureScreens` (set by the shell extension, empty in RodaPE).
- 2169A: on a feature screen the right-click gives only the desktop's own menu, the same as "Media ▾" on its bar,
  which now also has "Start a player" and "Feature desktops in Settings..." (`FillDesktopMenu`).
- 2190B, 2191A: resting on a program on the media bar shows its name, "Memory · Processor" (private working set and
  share of the whole PC, the window's process and all it started, `ProgramFigures`/`FigureReader`), and where it is
  and its state ("In the strip, efficiency mode · paused"). Read each second while the box is open, not otherwise.
  The bar no longer rebuilds its buttons when nothing changed, so the box stays open.
- 2192A-2194B: `FeatureWallpaper`, Roda's own window over the feature screen's area under the bars, kept just above
  the desktop (Roda's, or Windows' Progman/WorkerW), never activated: a field in the theme's bar colour, a large amber
  ▶ and "Media", and one line of the installed players of the Media list (`ProgramFinder`: App Paths, Start menu
  shortcuts, the user's Store packages, their app id read from the package's AppxManifest.xml); a click starts one.
  Windows' wallpaper is not touched.
- Tried live 7 Dec 12:47-12:52 (a second screen as the media desktop, theme Metal Light, beside Explorer): the wallpaper
  window lies under the two bars over the whole work area; drawn into a picture with PrintWindow, since the owner's
  Gemini window was already maximised there when Roda started and is not moved (roda-media-slice3\
  live-wallpaper-window2.png): light field, amber ▶, "Media", and Spotify, AIMP, Windows Media Player Legacy and IPTV
  Expert. Three faults found and fixed in the test: the wallpaper was sized before the bars docked (now the work area
  is read each time it is placed); under Metal Light the bar colour is a gradient, so the field fell back to dark navy
  under dark text (now the field takes the gradient's colours and the text follows the field); IPTV Expert had no
  icon (its app id is "expert", from its manifest, not "App"). Spotify's Store icon draws as a plain white disc.
  The short menu bar came a moment after the full one at start (seen in the first picture, right in the second).
- Tried live 7 Dec 12:54-12:59 (same setup; pictures 1-4 in roda-media-slice3): the Settings tab draws
  both screens, screen 2 "Media · One large with a strip", screen 1 "Main screen" with its tick greyed "(not the main
  screen)"; the Media list "(20 programs, 4 installed)". One fault fixed: the intro line was wider than the settings
  window (which sizes to its content) and ran off its edge; it and the footer now wrap at the drawing's width. The
  hover box on the test player: "Memory 14 MB · Processor 0.3 %", "Minimised, efficiency mode · playing". The
  right-click on the media screen's wallpaper gives Layout, Hide Roda's bars here, Start a player, The media list...
  (later), Feature desktops in Settings..., Stop using this screen as a feature desktop; the "Start a player" submenu
  opens but lay under masked windows in the test tool's picture. Not tried by the tool: the right-click on the main
  screen's desktop (the tool may not right-click the shell) and starting a player from the wallpaper.

## The Web page kind of feature desktops (1966D; branch claude/feature-web-page-1be034, 7 Dec 2026)

Decision page roda-web-page\index.html; the owner's answers, 7 Dec: 2275B 2276A 2277B 2278A 2279A 2280B
2281A 2282B 2283B 2284A 2285B (all as recommended).
- 2275B: a list of pages, each in its own Roda window; they show on the feature bar like programs and the three
  layouts arrange them.
- 2276A: a tick on each page, "My browser (my sign-ins and extensions)", off by default; ticked, the page opens in the
  default browser if it is Edge or Chrome, otherwise Edge (as 2156A).
- 2277B: the browser's app window (`--app=`) in the everyday profile, placed and framed by Roda like any program on a
  feature screen, not kiosk mode. The words of 1966D change from "kiosk mode" to "an app window of your browser".
- 2278A: one WebView2 profile for all of Roda's web pages, kept in Roda's own folder.
- 2279A: the feature bar shows the page names with the site's icon, and Back and Reload for the one in front; no address.
- 2280B: a link clicked to another site opens in the browser; moves the site makes itself (a sign-in) stay; links that
  ask for a new window open in the browser too.
- 2281A: Roda's own quiet page when a page cannot be reached, with the reason and Try now; it tries again every 30 s.
- 2282B: "Reload every: never / 1 / 5 / 15 / 60 minutes" on each page, never by default; not while you are typing.
- 2283B: pages are added on the Settings page, and from the bar's menu (Add a page..., Change..., Remove for the one in
  front). The list starts empty.
- 2284A: camera, microphone, location and notifications are asked, remembered per site, listed in Settings with Forget.
- 2285B: no downloads in Roda's window; the link opens in the browser.

Built (same branch, 7 Dec 2026), all behind `#if !RODAPE`; the WebView2 package (Microsoft.Web.WebView2 1.0.4370.26)
is referenced only outside RodaPE:
- `WebPages.cs` (pure, tested in `WebPageTests`): `WebPage` (name, address, inBrowser, reloadMinutes, zoom), saved in
  the `pages` list of each `FeatureDesktop` (kept when the kind changes); `WebRules`: the address made whole (https://,
  or http:// for localhost, home-network names and private addresses), the site of a host (bbc.co.uk, grafana.home),
  the link rule of 2280B (a sign-in page by its words stays, so "Sign in with ..." buttons work), the reload rule, the
  browser (Chrome when it is the default, otherwise Edge) and its `--app=` arguments.
- `WebPageWindow.cs`: Roda's window, no frame, one engine and profile in %LOCALAPPDATA%\Roda\Web; links, new windows
  and downloads to the browser; Roda's quiet page with Try now and a retry every 30 s (the engine's window is hidden
  while it shows, since a WPF element cannot lie over it); a site's question in a strip on top, saved in the profile;
  zoom saved with the page; "Copy address of this page" added to the right-click menu; memory level Low when not seen.
- `FeatureDesktopHost.Web.cs`: the pages open with Roda (a Web page desktop is for showing them; not asked, see below),
  when the screen is made one, and when a page is added; a page ticked "My browser" starts the browser with --app and
  claims the browser's next new top window within 20 s (oldest waiting page first). The layouts arrange the pages'
  windows; the bar lists every page (faint when not open, a click opens it) with ← and ⟳ for the one in front (Alt+Left
  and F5 sent to a browser window); the menu has Add a page..., Change..., Remove; unplugging hides Roda's windows and
  minimises the browser's, which come back with the screen. The browser's app windows are never slowed (their process
  is the whole everyday browser) and keep the title bar the browser draws.
- `WebPageDialog.cs`: the box for a page (Address, Name on the bar, Open it in: My browser, Reload every).
- Settings: the Kind box now changes the kind (`SetKind`); a Web page screen shows its pages with Change and Remove,
  Add a page..., and "Allowed and blocked for sites" with Forget (read from the profile through an open page).
- The wallpaper on a Web page screen with no pages says how to add one.

Defaults chosen without asking (confirm with the owner): the pages open when Roda starts, the browser ones too (unlike
2157A for Media, where nothing starts); a page left without a name shows its host on the bar.

Tried live 7 Dec 13:44-13:57 (a second screen as a Web page desktop, layout Grid; pages House on a local test server,
Down at an address that refuses, Weather = yr.no ticked "My browser", Chrome being the default). The PC was locked the
whole time, so the screen pictures are black and Roda's WPF windows drew black with PrintWindow; the state was read
with UI Automation and window positions instead (scripts in roda-web-page\live). Seen: House and Down
in Roda's windows and Chrome's Yr app window claimed and laid out as the grid's three tiles, also when Roda starts;
the bar with ←, ⟳ and House, Down, Weather; Down showing "Down cannot be reached ... Trying again every 30 seconds"
with Try now; Try now and "Weather" on the bar work through UI Automation; with House's server stopped, House showed
the quiet page, retried every 30 s, and came back by itself at the first retry after the server started. Picture of
House drawn: roda-web-page\live\grid-1.png. Two faults found and fixed in the test:
- The engine reports a refused connection as status Unknown with no HTTP code (found with a trace), which was taken
  for "the site answered with its own error page": no quiet page after a retry and no more retries. Now Unknown with
  no answer counts as unreachable ("no answer").
- Taking WS_CAPTION and WS_THICKFRAME off Chrome's app window left its own drawn title bar anyway; the browser's
  windows are now left as they are.
Chromium refuses port 9 outright, so Down never heals; that is the test address, not Roda.

Tried again unlocked, 7 Dec 14:03-14:20. Three more faults found and fixed:
- Roda's page windows lay under the feature wallpaper (the wallpaper keeps itself just above the desktop, and Roda's
  own windows were below it). FeatureWallpaper has a KeepUnder hook now: on a Web page desktop it sits under the
  lowest of the open pages. Picture: roda-web-page\live\live-grid.png.
- The page box from the bar's menu opened on the main screen; it now opens on the desktop's own screen (moved there
  once drawn). From Settings it stays over Settings.
- The page box's Reload list stood centred under the fields; it lines up on the left now.
Seen working: a link to another site opened in Chrome and the page stayed; a link asking for a new window opened a
Chrome tab; a download went to the browser and landed in Downloads; "Ask for the camera" showed the strip
"127.0.0.1 wants to use your camera. Allow / Block" (roda-web-page\live\camera-strip.png), and Block
gave the page NotAllowedError; a same-site link stayed in the page and ← on the bar went back; the bar's menu (Add a page..., Change House...,
Remove House, Layout, Hide Roda's bars here, Feature desktops in Settings..., Stop using this screen); Add a page made a
fourth tile and a bar button and was saved; Remove took it away again; the Settings section shows the pages table with
Opens in, Change and Remove. The USB-C cable to the second screen was pulled by accident: when it came back, the pages
were laid out again in their tiles and Roda stayed up. Two layout notes, as built: the grid puts the last-used page
first, as on the other kinds; a removal from the menu has no "are you sure".
Not tried: zoom (Ctrl+wheel saved per page), Back and Reload sent to a browser window, the typing check before a
reload, the Allowed and blocked list's Forget.
Norwegian (merged with main after the language thread, 7 Dec): every text above is in texts.json "nb_NO". Texts that
were glued together in code are whole sentences with {0} places now (the quiet page's reason and "Trying again" are two
lines, the hover box has one line per fact, the ask strip has one sentence per kind). Not looked at live in Norwegian.

## The Machines menu (built 7 Dec 2026, branch claude/machines-menu-20ee48; 1942A step 1)

- `src/Roda.Machines` (with `Roda.Machines.Tests`, 37 tests): `Machine`/`RemoteComputer` (the model), `Parsing.cs`
  (Hyper-V states, WSL names and the hidden list, wsb ids, .ssh\config and .rdp files, Roda's own .rdp text, engine
  tags), `MachineAlertRule` (1936B), `MachinesStore` (machines.json beside settings.json: remote computers, folders,
  Roda names, "Show hidden ones"; never a password), `HyperV` (WMI root\virtualization\v2: reading, RequestStateChange,
  Msvm_ShutdownComponent, VMConnect, Hyper-V Manager, "Allow my account" through Add-LocalGroupMember by the group's
  SID), `Launchers.cs` (Windows Terminal, WSL, wsb, Remote Desktop Connection, ssh), `RemoteImport` (what "Add a remote
  computer..." offers to tick), `NewMachine` (2116A, Hyper-V's own PowerShell commands, values passed in environment
  variables; qemu-img only if it is on the PC), `MachinesService` (readings, actions, alerts), `MachinesHost` (one
  service per run) and `MachineSearch` (2117A).
- In Roda: `Roda.MenuBar/MachinesMenu.cs` (the menu, lines, right-click menus, Turn off and Sandbox questions),
  `MachinesDialogs.cs` (name prompt, New machine window, Add a remote computer window); the menu is inserted after
  the About/Places menu in `MenuBar.xaml.cs`; `Search.xaml(.cs)` shows matching machines first. Setting
  `EnableMachinesMenu` (tick beside Places, hidden in RodaPE). Everything under `#if !RODAPE`.
- Reading: a full reading (WSL, Sandbox) when Roda starts and each time the menu opens; every 10 s only Hyper-V's
  states, and only when the account can read them (for the 1936B alerts). wsl.exe is not run in the background.
- This laptop (read only, 7 Dec): Hyper-V runs, the account is not in Hyper-V Administrators (WMI shows only the host;
  Windows is Norwegian, so Msvm_ComputerSystem.Caption is translated and VMs are told by their GUID Name); WSL has
  Ubuntu and docker-desktop, both stopped; Windows Sandbox is off; wt and OpenSSH are there; no .rdp files in Documents.
- First live look, 7 Dec 2026 (64-bit, beside Explorer, the owner's yes): "Machines" sits after Programs (About is
  hidden without about-menu.txt); the menu shows Virtual machines with "Your account may not use Hyper-V", "Allow my
  account to use Hyper-V...", Hyper-V Manager; WSL with Ubuntu (grey dot) and "Show hidden ones (1)"; "Add a remote
  computer...". Pictures in roda-machines-build. Added for it: "/ctl machines open|close|state" (the
  bar takes no focus, so a click tool cannot reach it while another window is in front). Note: the RodaPE build
  writes to the same bin folder as x64; build x64 again before starting a test Roda. "Machines" and its lines are
  English only, like the action centre's texts (the other menus come from the language tables).
- Not yet tried live: clicking a line, the submenus, right-click, the windows, the search box. The actions need a
  throwaway VM (his yes to
  make it, and to add his account to Hyper-V Administrators first). Never start, stop, save or change his existing
  machines, WSL distributions or Docker.
- Roadmap: the 3l status line went in on the owner's yes to its wording (7 Dec 2026); rows for 2112-2118 are not in
  docs/ROADMAP.md (wording needs his yes on a page).

## AI states and "Send to AI" (7 Dec 2026, branch claude/ai-states-1108e5, committed in 3f90b2a)

Built (1977A, 1985C, 1988A), nothing the user sees yet except the alert:
- `src/Roda.Ai` (plain C#, tests in `src/Roda.Ai.Tests`, 32 tests): `ClientProfile` (the format), `ProfileStore`
  (shipped `AiClients\` beside Roda.exe, then `%LOCALAPPDATA%\Roda\AiClients\`, same id replaces), `AiStateMessage`
  (the command's words, the hook's JSON on stdin or Codex's JSON argument), `AiSessions` (the list, states, names from
  the project folder, at most 32, sessions of closed windows taken off), `AiHub` (the one shared instance).
- Nine profiles in `src/Roda.Ai/AiClients` (Claude Code, Claude, ChatGPT, Copilot, Gemini, Codex CLI, Gemini CLI,
  LM Studio, Ollama). Gemini CLI's hook lines are from its documentation, not tried.
- `src/Roda/AiStateChannel.cs`: `Roda.exe --ai-state <session|-> <state> ...` and the listener (pipe
  `Roda.AiState.<session id>`, current user only, on without Developer tools, never in RodaPE). The command finds the
  session's window (a visible console, else the first parent process with a titled window), ends at once with 0 when
  Roda is not running, about 0.3 s a call. "Waiting" posts a blue action-centre alert with "Show it"; it goes when the
  session moves on. `Roda.exe /ctl ai` lists sessions and profiles.
- Found: Git Bash (Claude Code's hook shell) turns `/ai-state` into `C:/Program Files/Git/ai-state`, which started a
  whole Roda on 7 Dec (ended with /quit). Profiles write `--ai-state`; a mangled path still counts. The same trap
  applies to `/quit` and `/ctl` from Git Bash (not changed).
- Draft public text `docs/ai-client-profiles.md`: needs the owner's yes (card 2141) before it is committed.
- Tested: unit tests; the command against a stand-in listener from bash, cmd-free PowerShell and with the hook JSON on
  stdin. Not tried in a running Roda (ask before starting one).
- The owner, 7 Dec 2026, in chat: "I don't want any of the feature desktop icons to take up top bar space at all. They
  can have a secondary top bar, but I want to keep the top bar as unison as possible over all the desktops." So no
  AI session icons and no feature-desktop icons or marks on the menu bar of any screen; this changes where 1977A,
  1989A, 1965A and 1941B's marks show: on a secondary bar instead. Card 2131 (place on the top bar) withdrawn; the
  secondary bar's cards are 2142-2143.
- Answers of 7 Dec 2026 (page roda-ai-states), with the owner's notes in his words:
  2130B with A: the client's own icon with a coloured state dot. "as for the other feature desktops, I would rather
  not crowd the top bar, make a second bar underneath. Also we need one drop-down menu per feature desktop. Having the
  sessions name is recipe for disaster. Sessions are autonamed and closed within 400k context." So sessions are not
  told apart by their names (OPEN: the drop-down menu per feature desktop, a later card).
  2131 withdrawn (his rule above). 2132B done icons stay, dim after 10 minutes. 2133B at most six icons, waiting first,
  the rest behind "+n". 2142A the secondary bar is always there while it has anything in it and takes its height
  from the screen: "remember this is for the dedicated feature desktop. it makes no sense to hide it." 2143 answered
  "?" with "All the feature desktops": read as D, the secondary bar is on every feature desktop's screen (not on
  ordinary screens). 2134A blue, normal alert. 2135A Shift+Print Screen crops and sends. 2136C
  %LOCALAPPDATA%\Roda\AiPictures, 7 days, both changeable in settings. 2137B paste with Ctrl+V, then the old clipboard
  back. 2138A the path typed into the terminal. 2139A no AI window used yet: the Shift list opens. 2140A an "AI" page
  in Roda Settings. 2141A yes to docs/ai-client-profiles.md and the roadmap status line as shown (kind and media rows
  added before he answered; shown on the page).
- Asked in chat 7 Dec: where session states show before an AI desktop exists, since the secondary bar is on feature
  desktops only and the menu bar carries none. Closed the same day (in thread 1): 7 Dec 2026, in chat: A, build the AI
  desktop now (changes 1984B: the AI screen is built now, not in step 3; the session states show on its secondary bar;
  no stopgap in the action centre). The owner's words: "A, build the AI desktop now". Then: "we want to build these a
  little bit in paralell, to see if the implementations differ, and then do a best-of-breed comparison later". So the
  AI desktop gets its own feature-desktop base (the screen, the secondary bar, the layout button), built apart from the
  media desktop's (branch claude/media-desktop-22c3b6), with its choices written down here for the comparison. The
  client-profile format (Roda.Ai) stays shared. The roadmap 3n wording for this needs his yes to the exact text.

Built 7 Dec 2026, second thread (2140A, 1978C, 1979A-1981C, 1986A, 2135A-2139A), not committed, not tried in a running
Roda yet:
- `Roda.Ai`: `HookConnector` (Connect/Disconnect as text in, text out: JSON objects merged key by key, Roda's hook
  entries added after the user's own; Roda's entries are those running `ai-state` with `client=<id>`, so an old
  Roda.exe path is replaced; a file with comments or bad JSON is refused; Codex: one `notify` line at the top, refused
  when another program's notify line is there; line endings kept), `LineDiff` (the change shown), `AiPictures`
  (`%LOCALAPPDATA%\Roda\AiPictures`, names "Roda AI yyyy-MM-dd HHmmss.png", only those deleted, after 1/3/7/14/30 days
  or never), `SendTargets` (the window used last; the Shift list's order and the best guess: the session's full
  project path in the grabbed title beats its folder name as a whole word; the grabbed window is never its own guess).
  24 new tests (57 in Roda.Ai.Tests).
- Settings: `Settings.Ai.cs` (AiPicturesFolder, AiPicturesDays, EnableSendToAiHotKey). An "AI" page before Advanced
  (`SettingsAiPanel.cs`, hidden in RodaPE): one row per profile with what it takes and how it reports; hook and notify
  clients get "Connect <name>", "Disconnect", "Show the lines" and "Copy the lines"; Connect and Disconnect open a
  window with the change (+/- lines, far unchanged lines folded) and write only on yes; the first Connect keeps
  `<file>.before-roda` (never overwritten later); writing goes through `<file>.roda-new` and File.Replace. Then the
  pictures folder (Change, Open, Back to the default) and "Delete them", and "Open the profiles folder" / "Read the
  profiles again". The Keys list (1906A) has a "Send to AI  Shift+Print Screen" tick, with "taken".
- Send to AI (`SendToAi.cs`, `Commands\SendToAiCommand.cs`): the camera menu has a "Send to AI" submenu (Crop an
  area, Window in front, Whole screen), hidden in RodaPE; Shift+Print Screen crops and sends; "Send to AI" on the
  right-click menu of files and folders in Places and on the desktop (Roda's shell-item commands). Roda watches the
  window in front (a WinEvent hook) and sends to the AI window used last; Shift held at the click, or no AI window used
  yet, opens the list at the mouse ("matches the window you grabbed" under the guess). Apps: clipboard, window forward,
  Ctrl+V once Shift/Ctrl/Alt/Win are up, the old clipboard back after 1.5 s unless something new was copied. Terminal
  tools: the picture saved in AiPictures, the quoted path typed with SendInput, never Enter. A note at the mouse says
  "Sent to <client>". Apps are found by program file or app id (the window's, else the packaged process's); terminal
  tools by the sessions their hooks reported.
- Live test, 7 Dec 2026 (x64, the owner's go): the AI page, the Connect window, the camera menu and its submenu, the Shift
  list (with a test session from the real `--ai-state` command: "Claude Code: Claude (roda)" first, "matches the
  window you grabbed") and the Keys row (Shift+Print Screen registered, not taken) all drew as meant; pictures in
  roda-ai-states\live. Connect, Connect again (nothing written) and Disconnect on a copy of his
  ~/.claude/settings.json gave the file back byte for byte, and `.before-roda` equalled the original. His real
  ~/.codex/config.toml already has another program's notify line: the page shows it in red and Connect refuses. Roda
  found the Claude app as an AI window. Not tried: a real send (it would paste into his open chat), Shift+Print Screen
  pressed by hand, the right-click "Send to AI" in Places and on the desktop. Developer tools was ticked for the test
  and the settings file put back as it was. Seen in passing: on the Menu bar page the Settings window's content is
  about 3400 px wide (the Roda menu's entry ticks spread out); not from this work.
- New control commands for testing (desktop build): `settings [page=desktop|menubar|ai] [scroll=<px>]` (opens Settings,
  gives its hwnd), `picture target=wpf:<hwnd>` (a Roda window drawn from its own content, nothing in front of it),
  `menu name=<x:Name> [action=close]` (opens a menu bar item's submenu, e.g. CameraMenuItem then SendToAiItem),
  `ai action=targets` (the AI windows Send to AI finds, and the one it would use), `ai action=list [title=...]` (the
  Shift list; picking sends nothing), `ai action=preview|connect|disconnect client=<id> file=<copy>` (refuses the
  client's own settings file).
- Not built: "Send to AI" in the app bar's right-click menu (its lines are programs and windows, not files) and
  dropping on the AI screen or its mark (neither exists yet). Shift+Print Screen always goes to the window used last
  (Shift is part of the key); the list comes from Shift at a menu click.
- Cards 2130-2143 (page roda-ai-states): icon look and place, done icons, many sessions, the alert,
  the crop-and-send key, the pictures folder, pasting, the empty case, the settings page, the write-up. The menu-bar
  icons, Connect/Disconnect and "Send to AI" wait for them.

### The AI desktop (7 Dec 2026, third thread; cards 2144-2149)

The owner, 7 Dec: "A, build the AI desktop now" (before the Machines menu; replaces the order in 1984B), built as its own
feature-desktop base apart from the media thread's (claude/media-desktop-22c3b6, src/Roda.FeatureDesktops), so the two
can be compared ("best-of-breed comparison later"). Only Roda.Ai is shared.
- Answers of 7 Dec 2026 (page roda-ai-desktop-2), all as recommended: 2144A a screen becomes the AI
  screen by right-clicking its menu bar or desktop, "Make this screen a feature desktop" > AI, and "Stop using this
  screen for AI" there afterwards; the Feature desktops settings page (1960C) comes after the comparison, built once
  for all kinds. 2145A the AI desktop's own drop-down menu "AI" at the secondary bar's left end: the sessions with
  their states (click brings forward), Send to AI (Crop an area, Window in front, Whole screen), Layout, AI settings,
  Stop using this screen for AI. 2146B the strip shows live pictures of the windows (Windows' DWM thumbnails); the
  windows wait behind the large one in efficiency mode; a click swaps one into the large place. 2147C the strip is down
  the right side on a screen wider than 16:9, along the bottom on others, changeable in the layout list. 2148B the
  layout button opens a list of the three layouts with pictures, the one in use ticked (the same list under Layout in
  the AI menu). 2149A one icon per session (client icon with state dot, waiting first, 2133B), then one plain icon per
  AI window with no session; a click on either brings its window forward.
- Decided without a card (no choice under his cards): AI programs go to the AI screen (1939C with 1975B; a terminal
  once its session reports); the secondary bar is 22 px as shown on card 2142; the AI screen is remembered by the
  monitor's own id (model and serial) with the screen name as a fallback.

Live test, 7 Dec 2026 (x64, the owner's go, his choice B: the Claude app left out with a temporary user profile, three
conhost windows reporting test sessions with `--ai-state`): the wide screen (DISPLAY2, EDID id 30AEF3614750525A-V307ZRPG)
became the AI screen; Outlook and Teams moved off it to the laptop screen; the three terminals were taken, title bars
off; the bar showed "AI ▾", three Claude icons (amber, blue, green) and the layout button; the strip down the side
showed the two windows behind as live pictures; the grid put the three side by side; the AI menu and the layout list
drew as meant; Stop gave the title bars back and closed the bar. Found and fixed: the strip window kept WinForms' first
300 x 300 size (now Bounds and SetWindowPos both, AutoScaleMode None). Found, then fixed (thread 2's code, asked for
7 Dec): in Windows Terminal, direct or through Windows' default-terminal hand-off, `--ai-state` recorded the tab's
hidden "PseudoConsoleWindow" (a ConPTY window that Windows Terminal owns), not a real window, so the session was
dropped and the AI desktop could not match it to a window. It now records the window that owns the pseudo console (the
Windows Terminal window, rule in Roda.Ai/SessionWindowRule.cs, 4 tests); a classic console still records itself; a
pseudo console with no visible owner (an editor's terminal) falls back to the parent processes. Checked with a stand-in
listener on the pipe, no Roda: a `wt` tab and a hand-off tab both gave CASCADIA_HOSTING_WINDOW_CLASS (WindowsTerminal),
a conhost console gave ConsoleWindowClass. Limit: tabs in one Windows Terminal window share that window, so their
sessions show the same window. Then tried with real Claude Code hooks (claude -p with the profile's hooks in a
settings file of its own, the stand-in listener on the pipe, no Roda): Claude Code runs a hook with a hidden console
of its own, so the hand-off tab was matched to the Claude app's window. Fixed the same day: each parent process's
console is now asked on the way up (claude.exe's is the terminal's), before its top-level windows. After the fix a `wt`
tab and a hand-off tab gave the Windows Terminal window, a conhost console its own window, and a hook from a Claude
Code session inside the Claude app still gave the Claude app. Once the owner had logged the command-line claude in, the
rest was tried in a `wt` tab: a task that ran a tool gave working, working (after the tool), done and ended; an
interactive session asked to write a file with --permission-mode default gave working, then waiting at the permission
question; every one with the Windows Terminal window. (Without --permission-mode default this Claude Code wrote the
file and ran `echo hi` without asking, so no waiting came.)

Second live test, 7 Dec 2026 (x64, the owner's go, B again: the Claude app left out with the temporary profile; three
real Claude Code sessions, each in its own `wt -w new` window, with the profile's hooks in a settings file of their
own): all three windows were taken onto the AI screen and the bar showed them waiting (the permission question),
working (a 4-minute command) and done, in that order, with the Gemini window that was open; the strip and the grid drew
them. Closing a window took its session off within 3 seconds; Stop gave the title bars back, and Gemini came out of
efficiency mode. Found: an elevated window (an "Administrator: Windows PowerShell" console) stays on the AI screen;
Windows Terminal keeps its own tab row with its buttons, since it draws its own title bar (not fixed); with four
windows the grid's 3 + 1 rows left two corners empty, where the desktop and the elevated console showed.
Fixed the same day (the owner asked): the grid's short last row now shares the whole width (no empty corner; tiles in a
row keep one height, the last row's are wider; tests). An elevated window cannot be moved, sent back or minimised by
a Roda that is not elevated (tried: SetWindowPos and ShowWindow both give "access denied"), so Roda now says once in
the action centre that it stays, and why when Windows says it runs as administrator (the token's elevation), keeps
the AI windows and the strip above it while it is not the window in use, and forgets it (and takes the alert away)
once it is closed or moved off by hand, so it is tried again if it comes back. Tried live (B again, the owner's go): the
grid put the three terminals on top and Gemini across the whole bottom row; the action centre showed "\"Administrator:
Windows PowerShell\" stays on the AI screen" with the administrator reason. Found in that test: putting the AI windows
back on top with HWND_TOP does nothing while Roda is not the program in use (Windows answers yes and changes nothing);
"always on top" and straight back does work (Native.RaiseFromBehind), and then, with the console in use, it stayed in
front, and within a second of switching to another screen's window Gemini was above it again, the focus unmoved.
Pictures E-grid-filled.png and F-console-behind.png in roda-ai-desktop-2\live2. Settings put back
byte for byte; the test profile deleted; Roda quit. Roda.Search.Tests' HostAnswersOnThePipeAndStops failed in these
runs because a RodaSearchHost not started by this thread (since 11:32) held the search pipe; nothing here touches it
(it passed again once that host had gone).

Windows Terminal's tab row (the owner's A, 7 Dec 2026): it has no outside switch to hide it (focus mode is only inside
the terminal, in its settings, or a flag for a new window), so on the AI screen Roda clips it away with a window
region: the tab row's bottom is found with UI Automation (the Tab element; 56 px below the visible top on the wide
screen), the window is placed that much higher (Layouts.WithCutAbove, test) so what is left fills its place, the
region is set again after every move, and the strip's picture leaves the tab row out too (the thumbnail's source
rectangle). Release gives the whole window back. Tabs still change with Ctrl+Tab; the AI bar names the sessions.
Built and tested (22 AiDesktop tests). Seen live the same day (B, the owner's go, three real Claude Code sessions in
`wt -w new` windows): each got a 71 px cut (the tab row and the band above it), the grid and the large place showed
the terminals from their first line with no tab row or buttons, the strip's pictures left the tab row out, and Stop
gave each window its whole shape back (no region left). Pictures G-grid-no-tabrow.png, H-strip-no-tabrow.png and
I-after-stop.png in roda-ai-desktop-2\live2. Seen in passing, not changed: the 6 px gaps between
places show whatever lies behind (here the administrator console); the owner, 7 Dec: "the gap is not important right
now". Settings put back byte for byte; profile deleted; Roda quit.

Not tried in any of the live tests: the menu bar's and desktop's right-click lines (only through the control command),
a click on a strip picture by hand, unplugging the screen, efficiency mode's effect (Roda listed the processes behind
as in it), the Stop hook with a real Claude Code session that was then answered by hand. Pictures of the first test:
roda-ai-desktop-2\live; of the later ones: roda-ai-desktop-2\live2. In every test
Developer tools were ticked only for the test and settings.json was put back byte for byte (SHA-256 checked). The
Roda from the silly-ptolemy-63412f worktree was quit with /quit for the first test (the owner's yes) and not started again.

Built 7 Dec 2026 (third thread), committed on claude/ai-states-1108e5 (commits at the end of this section). Each choice is written so it can be
set against the media thread's base (its own FeatureDesktopSet, Layouts, WindowRule, OnePlayer):
- Projects: `src/Roda.AiDesktop` (WPF + WinForms, desktop build only, referenced by Roda.csproj under the same
  not-RodaPE condition as Roda.Ai) and `src/Roda.AiDesktop.Tests` (20 tests). Shares only Roda.Ai (profiles, sessions).
- The pure parts, tested: `Layouts` (the three layouts as rectangles in physical pixels; the strip is a fifth of the
  width or height, 6 px gaps, slots no larger than the large window's proportions; the grid picks the column count whose
  tiles come closest to 16:10, a short last row sharing the whole width; `Fit` scales a picture whole), `BarIcons` (2149A, 2133B,
  2132B), `WindowOrder` (most recently used first; the first is the large one; a new window goes behind and does not
  take the large place by itself), `ScreenKey` (the setting "monitor|\\.\DISPLAYn"; the monitor id is EDID bytes 8-15
  plus the 0xFF serial text; found again on another port; a different monitor on the old name is not the AI screen;
  two alike monitors fall back to the name), `Throttle.Plan` (a process goes into efficiency mode only when every
  visible window it has waits behind, so a browser that also runs a site app elsewhere is never slowed).
- `AiDesktopHost` (one per Roda, window thread): watches four WinEvents (foreground, move/size start and end, restore,
  show) and scans all top-level windows once a second. AI windows: an app its profile recognises (not a terminal
  profile), or a window an AI session reported from; minimised ones leave the layout until restored. Taking a window:
  title bar and edges off (WS_CAPTION and WS_THICKFRAME, only when it has a caption) and back when it leaves, when the
  AI desktop stops and at Roda's end (also on ProcessExit). Other windows on the AI screen move, centred and shrunk to
  fit, to the screen last worked on (else the main screen); one that cannot be moved (an administrator's window) gets
  one action-centre note, the AI windows are kept above it while it is not in use, and it is tried again once it has
  left and comes back; Windows Terminal windows lose their tab row by a window region (see above); a window dragged there goes back to where the drag began. Windows are placed by what the
  eye sees (DWM extended frame bounds), so the invisible borders fall outside; a window that will not take its size is
  tried three times, then left. Front and strip layouts stack the windows behind exactly under the large one (z-order
  right under it), so a click on a picture, alt-tab or an icon swaps one in without moving the others. Grid: no
  efficiency mode (all are in view).
- The strip (`StripWindow`): a WinForms window with no focus and no taskbar button over the strip, one DWM thumbnail
  per window behind (the whole window, proportions kept, refitted each second), a frame per slot, a lit frame on
  hover, a click swaps it in.
- The secondary bar (`AiDesktopBar`, `AiDesktopBarService`): a ManagedShell app bar on the top edge of the AI screen
  only, registered after the menu bar so Windows stacks it under it, 22 px, in the menu bar's theme colours. "AI ▾"
  menu (2145A): sessions and AI windows (click brings forward), Send to AI (the camera menu's three grabs, through
  `SendToAiHook.GrabAndSend`), Layout, AI settings..., Stop using this screen for AI. Icons: the client's colour with
  its first letter (Claude orange C, ChatGPT green, Copilot and Gemini blue) and a state dot (working blue, waiting
  amber, done green), dim at 45 % after ten minutes done. Layout button: a drawn picture of the layout in use; its
  list has the three layouts and "Strip by the screen's shape / at the side / at the bottom".
- `FeatureScreens` (Roda.ActionCentre): kinds register "is this screen mine" and their right-click lines; the action
  centre and app bar strips skip such screens and are made again when one changes (1964B). The menu bar's right-click
  shows "Make this screen a feature desktop > AI" (or "AI (moves the AI desktop here)", or greyed "needs a second
  screen"), and on the AI screen "Stop using this screen for AI". The desktop's menu is Windows' own and flat, so
  there it is one line, "Make this screen a feature desktop: AI" (`AiScreenCommand`).
- Send to AI with an AI desktop on: the window in front on the AI screen is the target (1981C), unless Shift is held.
- Settings: `AiScreen`, `AiLayout` (null = one large with a strip), `AiStripSide` (null = by the screen's shape).
- Control command for tests: `aidesktop [action=state|make screen=\\.\DISPLAY2|stop|layout name=front|grid|largestrip|
  side name=auto|side|bottom|menu which=ai|layout|close|bring hwnd=N]`.
- Known limits: a crash of Roda leaves taken windows without title bars (and Windows Terminal windows without their
  tab row) until they are restarted; the tabs of one Windows Terminal window share it, so taking a terminal with an AI
  session takes all its tabs, and their sessions all point at that window; the Claude app keeps whatever frame
  Electron draws; an administrator's window cannot be moved off the AI screen (it gets a note instead); the 6 px gaps
  between places show what lies behind (not important now, the owner 7 Dec).
- Commits on claude/ai-states-1108e5, none pushed: 6653771 the AI desktop base (2144A-2149A); e164af3 and 22d7c1a the
  session finds Windows Terminal's window, also with real Claude Code hooks; 34ae5c6 and c1542c8 handover notes of the
  hook and live tests; 23d5027 the grid fills every row, administrator windows get a note and stay behind; d03d459
  Windows Terminal's tab row clipped away; a2e790c roadmap 3n status (the owner's approved wording). Two files changed by
  another session are left uncommitted in this worktree: src/Roda.Ai/AiClients/gemini.json and
  src/Roda.Ai.Tests/AiTests.cs.
- Where it stands (7 Dec 2026, end of the third thread): everything the owner asked is built, tried live and committed.
  Open, nothing started: the comparison with the media desktop's base (claude/media-desktop-22c3b6) and, after it, the
  Feature desktops settings page (2144A); the "Not tried" list above; the gaps. Nothing waits on a card.

### One base for every feature desktop (7 Dec 2026; cards 2295-2302)

The AI desktop compared with the media desktop part by part (the owner: "compare it with the media desktop", and
"remember that there are other feature desktops too"): roda-compare-ai-media\comparison.md, page
roda-compare-ai-media\index.html. The owner's answers, 7 Dec, all as recommended, one changed later the
same day. Never ask these again:
- 2295A the media desktop's code (`Roda.FeatureDesktops`) is the shared base; AI becomes one kind in it, the AI
  desktop's better parts move into the base for every kind, and `Roda.AiDesktop` goes.
- 2296B (first A; changed by the owner: "Can we finish all the merges before we build?", then "b"): the AI branch goes
  into main first as it is, so main has two bases side by side for a while; the folding comes as a second pull request.
  Until then, do not make one screen both the AI screen and a feature desktop.
- 2297A the strip holds live pictures for every kind; the windows wait behind the large one, slowed.
- 2298A a kind's window comes to its screen when it opens (AI: also when its session first reports), and may stay
  where it is dragged afterwards.
- 2299A one layout button with the list of pictures for every kind; "Hide Roda's bars here" in each kind's menu; the
  bar is 22 px.
- 2300A one menu order for every kind: the kind's own lines, then Layout, Hide Roda's bars here, Feature desktops in
  Settings..., and "Stop using this screen for <kind>".
- 2301A 6 px gaps for every kind, with the feature screen's own background behind.
- 2302A the feature wallpaper for AI too: its mark, "AI" and the installed AI programs, a click starts one.
- Decided without a card (his cards, or no real alternative), to do in the folding: AI set up like every kind from
  Roda's desktop menu and the Feature desktops tab, never the main screen (2144A, 2165A, 2167B, 2168A); the short menu
  bar and the hide tick on the AI screen (2119A, 2164A, 1938D); every virtual desktop (2202A); hover figures (1991B);
  profile files for every kind's list (1988A); each kind's own strip side and size (2147C, 2153B); unplugging by 1969B
  (media paused and minimised, other kinds as normal windows); texts in texts.json (2255A); the EDID screen key, placing
  by the visible frame with three tries, the filled grid, the administrator-window note, AI's efficiency rule, Store
  apps' frames left alone, Windows Terminal's tab row clipped, strangers moved off at Roda's start; `ScreenRoles`
  kept and the AI branch's `FeatureScreens` removed.
- The merge into main (2296B, branch claude/ai-desktop-into-main): both screen registers kept for now. The edge strips
  skip a screen that either `ScreenRoles` (feature desktops) or `FeatureScreens` (the AI desktop) names, and both
  hosts listen to both. Shift+Print Screen (Send to AI) is registered before the screen grabber's key watcher, which
  leaves that key alone (`GrabLogic.KeyToGrab`). "All screens" (2217A) sends to the AI window used last, since no one
  window was grabbed. `AiDesktopHost` names `Roda.ActionCentre.FeatureScreens` with a using alias (main has a
  `Roda.Common.FeatureScreens` of its own). One log line of the AI desktop went into texts.json's "_keep". Until the
  folding, the menu bar's right-click shows two "Make this screen a feature desktop" entries: the shared one (AI greyed
  "(later)") and the AI desktop's own. x64 and RodaPE built clean; all 12 test projects passed (670 tests), 7 Dec.

#### The folding (7 Dec 2026, branch claude/fold-ai-into-feature-desktops from main at 8c8e8f2; 2295A, 2297A-2302A)

The second pull request of 2296B. AI is now one kind of `Roda.FeatureDesktops`; `src/Roda.AiDesktop`,
`src/Roda.AiDesktop.Tests`, `Roda.ActionCentre.FeatureScreens` and `AiScreenCommand` are gone. Built and tried live
(below).
- Where the AI desktop's parts went: `ScreenKey` (with `Throttle`), `WindowOrder`, `BarIcons` (file AiBarIcons.cs, not
  in RodaPE), `StripWindow` (one per feature desktop) and the Win32 calls (class `WinApi`, file WinApi.cs) moved into
  the shared base; its layouts merged into the shared `Layouts`; `AiDesktopHost` became `FeatureDesktopHost.Ai.cs`
  (the AI kind) plus `FeatureDesktopHost.Placing.cs` (for every kind); `AiDesktopBar` went, its icons and menu lines
  into the shared bar and menu. Its 22 tests moved to Roda.FeatureDesktops.Tests (FoldedAiTests.cs, the layout ones on
  the shared `Box`), with new ones for the fold.
- For every kind now (2297A-2301A): the strip holds live pictures (DWM thumbnails) of the windows waiting behind the
  large one, which run in efficiency mode; a click on a picture, alt-tab or the bar swaps one into the large place
  (the AI desktop's most-recently-used order, `WindowOrder`, one per desktop; media's player that just started still
  takes the large place, 2163A). One layout button on the bar showing the layout in use, opening the list of the three
  with pictures and the strip's side ("Strip by the screen's shape / at the side / at the bottom"; saved per desktop as
  `stripSide`, null = the kind's own); "Hide Roda's bars here" is in the menu only; the bar is 22 px. One menu order:
  the kind's own lines, Layout, Hide Roda's bars here, Feature desktops in Settings..., "Stop using this screen for
  (kind)" (also on the menu bar's right-click). 6 px gaps, the feature wallpaper behind them.
- Each kind's own: strip side and size (AI by the screen's shape and a fifth; the others down the right side and a
  sixth: `FeatureKinds.DefaultStripSide`, `StripFraction`); a new AI window goes behind the large one.
- The AI kind (2298A, 2302A, 2145A, 2149A, 1981C): its windows are the client profiles of kind "ai" that are apps
  (`AiPrograms`, read live from `AiHub.Profiles`) and any window an AI session reported from (`WindowFacts.SessionKind`
  in the pure `WindowRule`). Such a window comes to the AI screen when it opens and when its session first reports, and
  may stay where it is dragged afterwards (the AI desktop's "always pulled back" went). Its bar shows one icon per
  session with the state dot, then plain icons for AI windows with no session, six at most and "+n" (which opens the
  menu); hover gives the memory and processor lines like every kind. Its menu lines: the sessions and AI windows, Send
  to AI (three grabs), AI settings... Send to AI with an AI desktop on lands in the AI desktop's large window. Its
  wallpaper shows its mark, "AI" and the installed AI apps from the profiles; a click starts one.
- Taken over for every kind ("no real alternative" list): the screen is remembered by `ScreenKey` ("EDID id|screen
  name"); a saved device path from an older Roda, or a key whose monitor moved to another port, is rewritten when that
  screen is plugged in (`FeatureDesktopSet.Rekey`, tests). Placing by the visible frame (DWM extended frame bounds),
  three tries, then left. Store apps' frames left alone; Windows Terminal's tab row clipped by a window region and left
  out of its picture, given back with the frame. Frames back on `Application.Exit` and `ProcessExit`. A window Roda may
  not move (an administrator's window) gets one action-centre note (`Note`/`NoteGone`, posted by the shell extension),
  the kind's windows and strip are kept above it while it is not in use, and it is forgotten once gone or moved off by
  hand. Efficiency mode by `Throttle.Plan`: a process is slowed only when every window it shows, on any screen, waits
  behind (games and the web page's browser never wait behind). A safety scan every 3 seconds besides the window events,
  also once at Roda's start, so strangers already there are moved. Unplugging (1969B): media paused and minimised;
  the other kinds' windows left to Windows as normal windows (frames back) and moved back when the monitor returns.
  Window app ids are now read, so a Store app on a kind's list (Media's app ids, the Claude app) is recognised.
- Settings: `AiScreen`, `AiLayout`, `AiStripSide` are read once into `FeatureDesktops` as an AI desktop and then
  cleared (`IFeatureDesktopOptions.LegacyAi...`). `ScreenRoles` is the one screen register; the edge strips and the
  menu bar ask only it.
- Control command for tests: `featuredesktops [action=state|make screen=\\.\DISPLAY2 kind=ai|stop screen=...|layout
  screen=... name=front|grid|largewithstrip|side screen=... name=auto|side|bottom|menu screen=... which=desktop|layout|
  close|bring hwnd=N]` (was `aidesktop`).
- Not done in this pull request: 1988A's move of media's list (`KindPrograms`) into profile files of kind "media"; the
  AI list already comes from the profiles.
- Live test, 7 Dec 2026 (x64, the owner's go; the Claude app left out with a temporary user profile, three conhost
  windows reporting test sessions with `--ai-state`): the wide screen became the AI screen by its EDID key; the empty
  screen showed the 22 px bar ("AI ▾", the layout button) and the wallpaper's mark and "AI"; the three consoles came to
  it on their first report, title bars off, with the bar's three icons in their state colours; the two behind were
  slowed. `bring` swapped one into the large place; the grid put the three side by side with the gaps; the AI menu
  followed the 2300A order; the layout list drew with its pictures, the strip lines greyed in the grid; the strip at
  the bottom drew both pictures; Stop gave the title bars and full speed back and closed the bar. Found and fixed: the
  strip lay under the kind's wallpaper (its pictures hidden); the wallpaper now keeps under the strip too
  (`KeepUnder`). Seen, not changed: on the layout line in use WPF's tick takes the place of its picture. Not tried:
  a click on a strip picture by hand, unplugging the screen, the media, web and games kinds after the fold. Settings
  put back byte for byte (SHA-256); the temporary profile deleted; Roda quit.

## The app bar (built 6 Dec 2026, branch claude/app-bar-8e1505, merged into claude/action-centre-ab5678 the same day; 1798A-1800A, 1816A-1821A)

- In `Roda.ActionCentre`, sharing the action centre's edge code: `EdgeGeometry` (which screens get a strip, where the
  panel goes, the slide, pure and tested), `EdgeStripSet` (the strips of one side; the action centre uses it too now),
  `EdgeStrip` (a side: the left strip draws its thin line on the right), `EdgeTrigger` (unchanged), and
  `EdgePanelStyles.xaml` (the strip button, icon and pin styles, merged into both panels).
- `AppBarHost` (one panel, a strip at the left edge of every screen, opens on the screen the pointer rests on, the
  pin reserves 260 px), `AppBarPanel` (the rooms and their right-click menus),
  `WindowWatcher` (ManagedShell's window list plus the
  classic-taskbar sweep, as RodaBar; now only for the window search and for a click on a program that runs),
  `IAppBarOptions`.
- **Changed again (the owner, 26 Dec 2026): there is no Programs room.** The panel's rooms are Linux, Android and Phone.
  The Linux room (`AppBarPanel.Linux.cs`, `LinuxRoom.cs`) lists the shortcuts WSLg put in the Start menu (target
  `wslg.exe`, `ApplicationInfo.IsLinux`), seen through the AppGrabber's list by `LinuxRoomService` (MenuBarExtensions,
  registered in `LinuxRooms.Current`, as the Android and Phone rooms). Listing never starts a stopped system. A Linux window
  belongs to WSL's own `msrdc.exe` ("Remote Desktop"), so its program's name and icon come from the window (`LinuxWindows`).
  `wsl --install` on a PC without WSL ends without Ubuntu and wants a restart (`LinuxState.NeedsRestart`); with WSL there its
  window stays open as Ubuntu's terminal, so the room looks for the system, not for the end of the installer. No WSL: the
  set-up offer (`LinuxSetupParse` reads Microsoft's `DistributionInfo.json` for Ubuntu's size). Favourites, folders, all
  programs, pins, drop to pin and the taskbar-pin import are removed; `IAppBarPrograms` is gone, `IAppBarOptions`
  stays. A saved AppConfig.xml with a Quick Launch category still loads (the category is kept, shown nowhere). The
  Programs menu lists no Linux or Android program (their keys go in its `elsewhere` set); search finds them with
  `ApplicationInfo.KindTag`. The text below about 2596A's launcher describes the panel before this change.
- **Changed by 2596A (26 Dec 2026): the Programs room is a launcher, not a list of open programs.** Favourites (the Quick
  Launch category), folders (the Programs list's own groups, opened in place under a back line) and all programs A to Z,
  as tiles with the name beneath and the Android room's search bar (`AppBarPanel.Launcher.cs`; the list and the
  search rule are `ProgramList` in Roda.AppGrabber, shared with the Programs menu). A click goes to the program's
  window when it runs on this desktop (the one in front most recently, `OpenWindows.Running`), else starts it;
  Shift+click and middle-click start a new copy; Ctrl+Shift+click runs as administrator. The open programs, their
  windows, the desktop marks, "Show all desktops" (`AppBarAllDesktops`) and the "Close window(s)" lines are gone from
  the panel: the window bar has them. Its right-click menu got "Move to desktop" and the two "on every desktop"
  lines (`DesktopMenuLines`, shared with the front-program menu). Texts below about lines, open programs and the
  window menus describe the panel before this change.
- In Roda: `AppBarAdapters.cs` (MenuBarExtensions) keeps the pin in `AppBarPinned` and the pins in the Programs list's
  Quick Launch category (the Windows taskbar pins taken over at the first start); `MenuBarExtensionsShellExtension`
  starts and stops it with `EnableAppBar` (the tick, 1821A) and tells it about full-screen programs. RodaPE: none
  (`#if !RODAPE`, the tick hidden).
- Right-click on a program: Start (or Start a new copy), "Run as another user..." (1809C; Windows' own box, cancelling
  is not an error; not for Store apps), Unpin / Move up / Move down or Pin. Since 2596A the panel has no window lines
  and no Close lines.
- Control channel: `Roda.exe /ctl appbar open|close|pin|unpin|state` (state lists the lines), `picture appbar`, and
  `status` has an `appBar` part. After 2596A `state` lists the favourites, not lines. Roda.Mcp has `roda_appbar`. `appbar open` opens on the screen the pointer last
  rested on.
- Found and fixed in the live test: Windows taskbar pins read by a 32-bit program name "Program Files (x86)" for
  64-bit programs (Chrome), so a pin's program file is looked for in the other Program Files folder before windows are
  matched (nothing is saved). A packaged app's window may carry no app id (WhatsApp showed as "WhatsApp.Root"): a
  program in WindowsApps is now named and matched by its process's app id.

Live test (6 Dec 2026, 64-bit, the owner's four screens): a strip on all four left edges, including the main screen's
where it meets the left screen (1799A); a 80 ms brush and a normal-speed pass into the left screen do not open it;
resting opens it, it stays over the panel, closes on leave; it opens on the left, small (125 %, 325 px) and upper
screens; pinned, a maximised window ends at the bar (left edge 252 = 260 less the 8 px border) and grows back
unpinned; a title-bar pin under the bar hides while it is open. Not tried live: clicking lines, the right-click menus,
dropping a file to pin, "Run as another user...".

Numbers: 1800-1815 went past the 1780-1799 reservation below; check the Ianitor handover for a clash. 1816-1821 are
the app-bar session's page (roda-appbar, branch claude/app-bar-8e1505). 1822-1827 are the
virtual-desktop icon page (roda-desktops). 1828-1835 skipped (Ianitor used 1835A). 1836-1843 the
RodaPE-in-a-VM page (rodape-vm-drive). 1844-1849 programs per desktop and names
(roda-desktop-apps). 1850-1864 wallpaper and signing in (roda-wallpaper-logon); 1865 their roadmap
wording (roda-3k). 1866-1872 the rename (roda-rename). Ranges agreed between threads on 6 Dec: 1873-1899 Roda themes
(1873-1895 used, roda-themes, roda-themes-build and roda-themes-build-3; next free in it 1896),
1900-1929 menu bar options (1900-1906 used, roda-menubar; 1907-1914 the clock ideas, clock.html, and
1915-1923 clock faces, counts and converter, clock2.html, same folder, all answered; next free in it 1924), 1930-1959 Roda VM support (1930-1942 used, roda-machines; 1943-1951 engines and remote desktop,
roda-engines; 1952A the roadmap text for 1930-1951, roda-machines-roadmap, in docs/ROADMAP.md; next free
in it 1953), 1960-1979 Roda feature desktops (thread local_4901ca22, started 6 Dec; 1960-1973 used and answered, roda-feature-desktops; 1974 their roadmap text,
roda-feature-desktops-roadmap; next free in it 1975), and 1980-1999 also to the feature desktops thread
(claimed 6 Dec; 1975-1985 the AI desktop page, roda-ai-desktop, answered; 1986A in chat; 1987-1991 one template for
every feature desktop, roda-desktop-template, answered; 1992-1994 the roadmap text for 1975-1991,
roda-feature-desktops-roadmap-2, answered; next free 1995). The menu bar range is full: 1924-1929 the
top-bar survey page (roda-topbar, answered 7 Dec). 2040-2059 the Settings menu (2040-2055 used and answered, 2052-2055 the roadmap text; next free 2056; claimed 7 Dec by the
top-bar thread; page roda-topbar\settings.html).
Used by other threads without a claim here (found 6 Dec): 1995-2002 wheel wallpapers (roda-wallpaper),
2003-2014 the first run (roadmap section 3q), 2015-2025 the info stamp (roda-info-stamp).
2100-2129 Roda VM support (claimed 6 Dec, when 1930-1959 filled up; its first claim of 2000-2019 clashed and is
withdrawn): 1953-1959 and 2100-2104 containers, front and back ends, the Linux desktop in WSL
(roda-containers); 2105A their roadmap text, roda-containers-roadmap, in docs/ROADMAP.md; 2106-2111 after the FreeRDP probe (roda-freerdp-next, answered); 2112-2118 the first Machines menu's
open points (roda-machines-build, machines-menu thread, 7 Dec); 2119-2120 the short bar on feature desktops and
where Machines shows (asked in chat, 7 Dec); 2121A databases in the Machines menu (asked in chat, 7 Dec); next free 2122. 2170-2179 the light Roda mark and the exe's icon
(claimed 7 Dec by the dark-title-bar thread; roda-theme-titlebars; answered 7 Dec: 2170B a white
square with a grey edge and a deeper amber wheel, ApplicationLight.ico, shown on Roda's windows under a light theme;
2171 Keep as is, Roda.exe keeps the dark mark). 2150-2169 the media feature desktop build (claimed 7 Dec 2026, branch claude/media-desktop-22c3b6; page roda-media-desktop; 2130-2149 are thread A's, on its own branch; 2163-2164 answered 7 Dec; 2165-2169 the third slice's page, roda-media-slice3, answered 7 Dec). 2170-2189 the action centre's stopwatch, timers and alarms (claimed
7 Dec by the stopwatch thread, branch claude/stopwatch-4bed05; page roda-stopwatch; answered 7 Dec,
2170A-2184A). The two claims were made the same day on separate branches, so 2170 and 2171 are used twice: say
"light mark 2170B" or "stopwatch 2170A" where it matters. No number was changed, since he has answered both. Next
free 2190. 2190-2194 the media desktop's third slice (claimed as 2190-2199 on 7 Dec, branch
claude/media-desktop-slice3-e504f5; only 2190-2194 used, answered 7 Dec on the same page; 2195-2199 left to virtual
desktops). Claimed in other worktrees on 7 Dec (seen there, not yet here): 2195-2214 virtual desktops. 2215-2234 the screen grabber's clipboard and keys (claimed 7 Dec 2026 by the
screen-capture thread, branch claude/screen-capture-681bd7; page roda-screen-capture). 2235-2254 the
gaming feature desktop (claimed 7 Dec on its branch, claude/gaming-desktop-2c15f6). 2255-2274 the Norwegian
translation (claimed 7 Dec 2026 by the language thread, branch claude/language-6b3150; page
roda-language\index.html; 2255-2269 used and answered). 2275-2294 the Web page kind of feature desktops
(claimed 7 Dec 2026, branch claude/feature-web-page-1be034; page roda-web-page; 2275-2285 used and
answered). 2130-2149 the AI states and "Send to AI" build (claimed 7 Dec 2026, branch claude/ai-states-1108e5; page
roda-ai-states; 2144-2149 the AI desktop). 2295-2314 the comparison of the AI desktop with the media
desktop (claimed 7 Dec 2026, page roda-compare-ai-media; 2295-2302 used and answered). 2315-2324 the update buttons; 2325-2339 the info stamp's second page; 2340-2359
per-screen desktops (branch claude/per-screen-desktops-2ab96a). 2360-2369 the menu bar's pop-ups, toasts and roadmap
lines (claimed 7 Dec 2026, branch claude/menubar-look-fixes-c1fa9f; page roda-menubar-look; 2360-2363 used and answered 7 Dec: 2360A 2361A 2362A 2363A, see ROADMAP
3v). 2370-2389 the Programs menu's first open and its program classes, freedesktop's categories (claimed 8 Dec 2026, branch
claude/programs-categories-main; page roda-programs-decisions; 2370-2382 used and answered 8 Dec, see
docs/programs-categories-handover.md). 2390-2399
Ianitor on PowerShell 7, step 3 (claimed 8 Dec 2026 by the pwsh 7 stick thread; page
ianitor-pwsh7-stick; in Ianitor main through Erlbon/Ianitor pull request 5). They were first claimed as
2315-2324 on 7 Dec, but that claim was never committed and clashed with the update buttons, so they were renumbered
on 8 Dec: 2390-2393 used and answered (2390B 2391A 2392A 2393A; first asked as 2315-2318). 2400-2409 the names of
the first Spokes, Roda's engines (claimed 8 Dec 2026 by the SoMe/Steam thread; page roda-spoke-names;
see ROADMAP section 5; 2400-2404 used and answered 8 Dec: 2400A 2401A 2402B 2403B 2404A, so Spoke-Garrio,
Spoke-Fruor, Spoke-Otium, Spoke-Negotium, Spoke-Struo). 2410-2419 Ianitor on PowerShell 7, step 4: 7 as the default shell (claimed 8 Dec 2026 by
the pwsh 7 default thread; page ianitor-pwsh7-default). 2420-2429 the clock's menu (claimed 8 Dec 2026 by the start-time
thread; page roda-clock-menu; 2420-2426 used and answered 8 Dec: 2420B 2421B 2422A 2423A 2424 2425B
2426B). 2430-2479 the Ianitor code review of main
66ecbd3..e0bcd12 (9 Dec 2026, 50 cards; all answered 9 Dec: Yes to all except Later for 2458, 2463, 2476 and 2478; fixes
in Erlbon/Ianitor pull request 11; record ianitor-dev\records\ianitor-code-review-2026-12-09, answers in
answers-2026-12-09.md). 2480-2499 still free. 2506-2515 Spoke-Vigil (roadmap 3x). 2530-2545 the naming review (9 Dec 2026, roadmap section 6; first claimed as 2510-2525, renumbered by adding 20 because of the clash with Vigil; all answered 9 Dec; decision page https://claude.ai/artifact/TDwpNkV9g6rHvdWW2XwA6d). 2546-2559 the status panel's clock, calendar and task list (9 Dec 2026, the build thread for roadmap 3y's task list row and the 8 Dec big-clock idea; 2546-2552 answered 9 Dec: A, A, C, B, A, A, B). 2553A the top rows, in chat; 2554-2557 clock faces, answered 9 Dec: A, A, C, A. Next free 2558 in it. 2560-2579 remote desktop, client and server: the roadmap's gaps (claimed 9 Dec 2026, branch claude/remote-desktop-gaps-72fcde; page roda-remote-desktop; 2560-2578 answered 9 Dec, all as recommended: 2560A-2574A, 2575D, 2576A, 2577B, 2578A, see ROADMAP 3aa; 2579A VNC, in chat the same day). 2580-2589 remote desktop standards, the VNC and other standards discussion in chat (claimed 9 Dec 2026, branch claude/remote-standards-spice; 2580B SPICE answered 9 Dec, see ROADMAP 3aa; 2581A QEMU issue 1426 and 2582B WHPX testing, in chat 9 Dec after the QEMU research, branch claude/qemu-windows-2581, see ROADMAP section 4; next free in it 2583). 2590-2595 the bar changes of the 10 Dec 2026 UX review (worklist W4-W9: flat menu-bar items, close cross on hover, program name on window-bar buttons, one meaning for orange, status icons and tray toggle, dimmed minimised windows; page roda-ux-review; answered 10 Dec 2026: 2590A 2591A 2592A 2593B 2594A 2595A; 2592's note: "the line is for the program name; set the default to not show the exe", so A with the program name as the default; built in branch claude/ux-bars-b). 2593 changed to A the same night (10 Dec 2026), after he saw the build: "what happened to saving the amber for the important things? I thought the roda icon was going to turn white?", then "Yes, white"; the wheel button on the menu bar is in the text colour (branch claude/roda-mark-white). The rest of 2594A (W8) was built on 11 Dec 2026 (the owner, "Yes, build them"): the volume and search icons on the menu bar are drawn paths in the bar's text colour, 24 DIP (were small bitmaps), the volume with its four states (muted, off, low, full: `StatusIcons` in Roda.Common). The old bitmaps are still in the themes for the search box's own icon. 2596-2599 the program panel as a launcher (claimed 10 Dec 2026 by the WineDroid and Android panels thread, branch claude/program-panel-launcher; 2596A answered 10 Dec in chat, see ROADMAP section 6; 2597 its name, Keep as is (program panel), answered 10 Dec in chat; 2598B WineDroid ported to native Windows, answered 10 Dec in chat, see INSPIRATION.md; 2599B that fork starts as a private repo of our own, answered 10 Dec in chat). 2600-2609 the WineDroid Windows port (claimed 10 Dec 2026 by the same thread; 2600A the fork's repo is Erlbon/winedroid, answered 10 Dec in chat; next free in it 2601). 2610-2619 the desktop button in the middle and the full-height
status panel (claimed 10 Dec 2026, branch claude/desktop-centre-decisions; page roda-desktop-centre; 2610-2615 answered
10 Dec, all as recommended: 2610C 2611A 2612B 2613A 2614B 2615A, see ROADMAP 3ab; 2616A every item on the menu bar's
left side as an icon button (Roda, Programs, Places, Machines, Settings, the folders), decided in chat 10 Dec and
corrected the same day: the first record wrongly kept the menus' names; next free in it 2617). 2630-2649 QEMU machines in Roda, the Machines menu's QEMU kind and its interface (claimed 10 Dec 2026, branch claude/machines-qemu-7a4c42; first claimed as 2610-2629, renumbered by adding 20 because of the clash with the desktop button and status panel; page roda-qemu-machines; answered 10 Dec 2026: 2630A 2631A 2632A 2633A 2634C 2635A 2636A 2637A 2638C 2639A 2640A 2641A, and 2642B C:\Roda in chat, see ROADMAP section 4; next free in it 2643). 2620-2630 the Spoke Manager, which adds, updates and removes Spokes and other extra parts (claimed 10 Dec 2026 as 2620-2639, branch claude/spoke-manager-decisions, but not pushed until after the QEMU machines claim reached main, so 2631-2639 are given up and 2630 is used twice: say which; page roda-spoke-manager, outside the repo; answered 10 Dec 2026: 2620C 2621A 2622A 2623B 2624A 2625B 2626A 2627A 2628A 2629A 2630A, see ROADMAP 3ac). 2630-2641 were used a third time, for retiring the menu bar clock into the status
panel's clock block (claimed 10 Dec 2026 as 2630-2649 on branch claude/clock-retire-226cf1, which reached main later
through pull request 89; page roda-clock-retire; answered 10 Dec: 2630C 2631A 2632A 2633A 2634A 2635A 2636A 2637B
2638A 2639A 2640A 2641A, with notes on 2630 and 2631; RodaPE's bar clock stays, answered "A" in chat; 2642-2649 given
up): say which thread when quoting 2630-2641. 2650-2669 Android apps in the program panel, with WineDroid as an outside engine (claimed 10 Dec 2026, branch claude/program-panel-android-apps-deaf0f; page roda-android-apps, outside the repo; widened the same day to the left bar as a room manager, with Android apps as its first room; all answered 10 Dec 2026: 2650A 2651A 2652B 2653C 2654B 2655A 2656A 2657A 2658A 2659A 2660B 2661B 2662A 2663A 2664C 2665A 2666A 2667A 2668A 2669A, see ROADMAP 3ad; the range is full). 2670-2679 the Spoke Manager's first slice (claimed 10 Dec 2026, branch claude/spoke-manager-slice1; page roda-spoke-manager-slice1, outside the repo; 2670-2672 answered 10 Dec 2026: 2670A 2671A 2672C, see ROADMAP 3ac; 2673-2677 the second slice, answered 11 Dec 2026: 2673A 2674A 2675A 2676B 2677A, page roda-spoke-slice2, branch claude/spoke-manager-slice2; next free in it 2678). 2680-2689 claimed 10 Dec 2026 for the desktop button and status panel build (branch claude/desktop-centre-build, ROADMAP 3ab): 2680 is the setting that shows names beside the left-side icon buttons. 2690-2699 fewer wake-ups in an idle Roda (claimed 11 Dec 2026, worklist W10, branch claude/wake-fixes; page roda-timer-decisions, outside the repo; answered 11 Dec 2026 about 09:25: 2690A 2691A 2692A 2693A 2694B 2695B 2696B 2697A 2698A; on 2691 the owner asked "Will these disappear if we run Roda as a shell?", answered in chat: the taskbar check does, the tray check does not; see ROADMAP 3af; 2699 free). 2700-2719 the volume controls (claimed 11 Dec 2026, ROADMAP rows 887 and 888, branch claude/volume-controls; page roda-volume-review, outside the repo; answered 11 Dec 2026 about 13:19: 2700A with a foldable programs section and the volume control drawn as a wedge, not a line, 2701A 2702B 2703A 2704B 2705A 2706A; 2707 and 2708 answered in chat on 11 Dec 2026: at 13:38 the owner said "this is a good concept, start building" about a stepped edge for the master and a stepped line for each program, with a live meter (2708A); a "solid" master drawing was the session's own addition, never his candidate, and he rejected it; at 13:43 he answered 2707A on the page roda-volume-review (the stepped edge with a needle for the master, the stepped line for the programs): "it looks retro and also futuristic"; see ROADMAP 3ag; next free in it 2709). 2720-2729 Roda's typeface (claimed 11 Dec 2026, branch claude/design-rules, `docs/design.md`; page https://claude.ai/artifact/8Zc5DbdtQxYJoad9sGz9TH: 2720 the text face, 2721 the title face, both answered 11 Dec 2026: "2720: Jost · 2721: same as text", built in PR #118; 2722 the corners, 2723 the ornament and 2724 circles where possible, answered 11 Dec 2026: "2722: cut · 2723: double lines · 2724: no circles" ("I am not sold on round icons yet"), page https://claude.ai/artifact/65Bj6GomPy41pRmoR6U5GX; 2725 answered: "2725: Atkinson Hyperlegible Next" for text at 11 px and below, built in PR #120; next free in it 2726). 2730-2739 the Programs menu's switch between Windows, Linux and Android programs (claimed 11 Dec 2026, branch claude/linux-programs-wsl; the owner: "I think we need a switch or a slider from the pc program menu to linux"; page https://claude.ai/artifact/1gqnkfu9SBkeGJMEZi4qGr: 2730 the control, 2731 its stops, 2732 the words, 2733 a PC without Linux, 2734 where it opens, 2735 what search covers; all answered 11 Dec 2026: 2730A 2731A 2732A 2733A 2734A 2735A (ROADMAP, "Linux programs through WSL"); not yet answered; next free in it 2736). 2740-2749 Milestone A, your phone in Roda through scrcpy (claimed 11 Dec 2026, branch claude/android-milestones; the owner: "Microg and screen mirroring sounds like a nice pair of the next milestones"; ROADMAP "Next milestones"). Page made 11 Dec 2026 for 2740-2746 (where the phone shows, back/home/recent, the phone's apps, pairing, a phone plugged in by cable, when the phone goes away, its sound), https://claude.ai/artifact/X6nFv8HoNtyFcrPuF4vhbU; all answered 11 Dec 2026: 2740A 2741A 2742A 2743A 2744A 2745A 2746A (ROADMAP, Milestone A); not yet answered; next free in it 2747. (Milestone B's claim of 2750-2759 moved to 2760-2769, below.) Next free 2730 for other threads.
2760-2769 Milestone B, microG in WineDroid, the store and Google sign-in (claimed 11 Dec 2026, branch claude/microg-numbers; moved here from 2750-2759, which both Milestone B and the Code room claimed the same day; the Code room's answered cards keep 2750s; no page yet). 2750-2759 the Code room's job dispatcher and quota indicator (claimed 11 Dec 2026; page roda-code-room-dispatcher, outside the repo; handover docs/code-room-dispatcher-handover.md; answered 11 Dec: 2750A 2751A 2752B 2753A 2754B 2755A, all as recommended; ROADMAP section 3ah).
2770-2779 Roda's folder anywhere you choose, everything in it (claimed 12 Dec 2026, branch claude/roda-folder-decision; answered in chat the same day: 2770A 2771B 2772A 2773 (all three places) 2774B; ROADMAP section 3al. 2775-2778 asked 13 Dec 2026 on the page "Roda's folder, everything in it" (outside the repo), answered 2775A 2776A 2777A 2778A; 2779 free).
2780-2789 the status column joined, programs' tray icons in the status panel, and Windows' notifications there (claimed 12 Dec 2026, branch claude/status-column-review; page roda-status-column-review, outside the repo; 2780B answered in chat 12 Dec 2026: the head and foot stay in the bars but are drawn as one column with the panel, the bars' lines stopping at it and one line down its left side. The owner on the 10 Dec build: "you are treating the top and bottom parts as if they were normal parts - there is literally no difference to what it was before". 2770-2779 is claimed by the Roda folder thread). Answered on the page 12 Dec 2026: 2784A (a program's tray icon can be hidden into a folded "Hidden (n)" line), 2785A (several Windows notifications from one program fold into one line with a count; Roda's own alerts are never folded with them), 2786A (Roda pops a Windows notification up only where Windows shows none of its own, as the VM round tells; do not disturb applies; Windows' switch left alone, 1306), 2787A (dismissing in Roda also removes it from Windows' list). 2781-2783 withdrawn the same day, never answered (the owner: "They are options given by someone who is trying to do the smallest changes possible, and still be windows, not something else"); replaced by 2788, the choice between three directions for the column (program cards, the pillar, running programs), on the same page. 2788 answered in chat 12 Dec 2026, B widened: "the pillar is in the right direction, but much to narrow to do our other tasks", and "I do NOT want this three piece panel ... It is supposed to be one long part. I want the clock to sit on top, showing the one-line clock if the panel is closed. If not, it takes the last form you gave it. We might have to change how the top line displays, so it stays the same." So the status panel is one window from the screen's top edge to its bottom edge, always there; closed, its top is the one-line clock, open (380 DIP) the big clock block; this overtakes 2780B and 2613A/2614B's head and foot. 2789, the pillar's closed width (150, 220 or 60 DIP), asked on the page; the status icons under the clock and Window list and Show desktop as its last row are the page's reading, to be confirmed. The range is full. 2789C answered in chat 12 Dec 2026: "I think we need a mockup of the reduced 60 dip bar, icons only to see what will work. What can be compressed, what can't? Think functions, not graphics. The other ones are not options." He also said the pillar drawings still showed a three-part panel ("Which I said NO to"): the rail has no cell lined up with the menu bar or the window bar and no bands across it. On the bottom: "The windows list and show desktop buttons I am not crazy about. open to a review/change. If they have to be there, stack them vertically as icons ... Put a system function inside of them. A user icon on top, which owns the "ego" part - we have to build that sometime", and "So lower right corner is where we go for the system functions. Always." The page now shows the 60 DIP rail at true size with every function sorted (fits, fits compressed, cannot be compressed) and the system corner at its foot. Asked in chat the same day, "I am wondering if we want to keep that vertical slice with the RODA icons the same when it is opened as well", then "yes, draw it": the open state is drawn with the rail unchanged and 320 DIP of content to its left, the system card at the bottom beside the corner (not yet answered as a card). Corrected the same day after I put Show desktop in the corner: "Do I need to say I want the Shut down option as the BOTTOM on the closed panel?" The power sign (Shut down and the other system functions) is the very last item at the rail's bottom, in the screen's lower-right corner, open or closed; the corner reads, top to bottom, You, Window list, Show desktop (both under review), power. Opening, corrected the same day: "I want the entire thing bar to move when we expand, so the new parts are on the right side, not the left." The whole rail, unchanged, slides 320 DIP left; the content opens on its right against the screen edge, with the system card at its bottom right. Icons: 2790 (deco-styled pictograms) withdrawn ("these icons are all pictograms. Nothing original"); 2791 asks among instruments, lettered plaques, one glyph family, and lamps with engraved labels (page roda-rail-icons). Today's bar icons blur because BarIcons draws on a 16 grid and scales 1.4x (the wheel by Viewbox); whatever is chosen is drawn at final size on whole pixels per scaling. Same day: plaques and the glyph family ruled out ("Did someone forget that this should be novice friendly"); words are whole, never abbreviated. 2791 now compares 0, today's icons refined (thin, exact, light: "We need superclear, elegant icons. That heavy look is right out the door"), 1+4 instruments and lamps, and 4 lamps only, each drawn in every state.
2790-2799 the icon style (claimed 12 Dec 2026, branch claude/status-column-review; page roda-rail-icons, outside the repo; the owner: "the icons needs a critical view. Do they read as art deco?"; 2790 the style for Roda's own icons, drawn on the 60 DIP rail; design.md section 11 lists the icon style as open). 2791 was never answered as a card: its lamps and words went out in chat on 12 Dec 2026 ("text does not work on the small bar"; lamps with words "unreadable"), and today's set redrawn thin was the only one left standing ("but I had hoped for something more"). 2792-2794 claimed 12 Dec 2026 on branch claude/rail-icons-13ca71 (page roda-icon-line, outside the repo), replacing 2791: icons with no words whose drawing carries the value. 2792, the line Roda's icons take: 0 today's set thin (the yardstick), A the curved line (familiar pictures; waves, arcs, fill and ring lit to the value), B the cut line (every curve a 45° cut; sound as the stepped wedge, the network a stepped fan, the battery an upright stepped cell after the Nilometer, the timer an hourglass, light mode a rising sun over a double line), M mixed (A's pictures for the tools, B's wedge, fan, cell and sun for the status). 2793, how a value is lit: A in the line's own colour with unlit steps faint, B as enamel in the accent (a new meaning for the accent). 2794, how alerts and tasks show how many: A a digit, B pips (one each up to four, then a bar). The page draws every icon at its final size on whole pixels, worked out per scaling (one pixel of line up to 150 %, two from 175 %), and shows each scaling pixel for pixel. Not answered yet; nothing built. The owner on the first round, 12 Dec 2026: "Some of these are an improvement, some of these are ideas a human designer would have left in the trashcan. That volume icon with the staggered wedge? useless. replacing the light/dark mode with a sunrise? Completely bewildering. Putting the pin in at the middle? And NOT adhering to my prior design notes that a pin should be shown as pushed in when open? Unforgivable", and "That sandclock is the weakest of all the timer concepts". So, ruled out for icons: the stepped wedge as the sound icon (it stays the volume control's own shape, 3ag), a sunrise for light and dark, the hourglass. The pin is never redrawn: it is the approved pin of 10 Dec 2026 (IconPin pushed in and filled when pinned, IconPinOff with the needle showing when not; `EdgePanelStyles.xaml`), and it sits at the very top of the rail, above the clock (the owner, 12 Dec 2026: "Where would you put a pin in something to keep it up? That is the correct place to put the pin"; my first reading, first of the tools, was wrong). Whether the pin above the clock is what he means, or the clock first with the pin right under it, is to be confirmed, since 2788 put the clock on top. 2795 claimed 12 Dec 2026 (same branch and page) after the owner, the same hour: "That pin might not work for this panel in this incarnation. We might have to have a < > to open and close, and leave the pins for the normal windows." 2795, what opens and closes the rail's panel: A the pin at the top (pushed in while open), B an arrow at the top (pointing left while closed, the way the rail moves; right while open), with pins kept for windows' keep-on-top only. What B means for opening at the borderline and closing when the pointer leaves is not decided; the page says so. 2795B answered in chat 12 Dec 2026: "The arrow". The rail's panel opens and closes with an arrow at the top of the rail; the pin leaves the status panel and stays for windows (keep on top). This overtakes the pin in the panel (1760A, RebuildStrip's "pin first") for the rail. Placed the same hour (the owner: "I want my clock as the topmost line. Move the arrow to sit outside of the panel. On the top line, it will sit in the top menu bar area."): the clock is the rail's first line, as 2788 said; the arrow is not on the rail but just left of it, at the right end of the menu bar, on the clock's line. The owner's verdict on rounds one and two, 12 Dec 2026: "nothing you have shown has been more original or better than todays set thin. It is as you either did not want or understood the task", then "you need to add mac and windows icon. Compare - find similarities and find ways to make them more unique." So A and B are not taken (they are Windows' and macOS's pictures with values added, B with cut corners); 2792 stands unanswered with 0 the best so far. The page now sets Windows 11's and macOS's status icons (sketched from memory for the comparison, not their artwork, and never in the repository) beside today's set, lists what all three share (the same pictures, seen flat from the front, one even line, one colour) and the ways to differ. 2796 claimed the same day: a first test of one way, the thing itself drawn in depth as the approved pin is (a horn for sound with rings in its mouth lit to the level, a mast with rings spreading on the ground for the network, an upright cell with bands for the battery), asking whether to draw the whole rail that way (A yes, B no). Decided in chat the same hour: "remember, I am a fan of retro. But keep todays set thin as an optional icon set for users, in any case. They work." So today's set redrawn thin (0) is built whatever 2792 and 2796 bring, as an icon set the user can choose; Roda's own set, if one is found, is the other. Retro objects are welcome in it. On the first depth test, the same hour: "I like the concept of depth drawings. However, the ones you have shown are too overly complicated. The horn looks like an onion." So depth is the direction for Roda's own set (2796 leaning A, not yet answered as a card), with few lines: no rings inside rings. The test is redrawn simpler: the horn with plain waves leaving its mouth, the mast on three legs with waves to both sides, the cell with three bands. Also his: "adding a lot of circles is not a good look for small icons", so rings and ellipses are kept to the fewest an object needs. I still left the battery as a cylinder of stacked ellipses ("You didn't get the message on the battery icon, did you?"); a block with straight edges was tried and turned down ("That blocky battery does not line up with ANYTHING"). His answer: "Keep the battery design, just drop all the extra circles. draw the outline in depth." So the battery is the upright cell as an outline in depth only (top, two sides, bottom edge), filled from the bottom to the charge; no bands, no extra rings. The rule for the set: an object's outline in depth, and nothing drawn on it that the outline does not need. On the horn: "for the speaker, you are in no mans land. Either use a full bullhorn - or a proper speaker", with pictures of a PA horn and a speaker driver, then "Or an actual loudspeaker - The two drivers top-bottom might be an idea", with a picture of a two-way cabinet. 2797 claimed 12 Dec 2026 (same page): the object for sound, A a full bullhorn (a flared bell on its body), B a speaker driver (rim, basket, magnet), C a loudspeaker cabinet with two drivers one above the other; each with plain waves lit to the level. The plain cone is out. All three turned down the same hour: "None of them does it for me. None of these fit into an art deco setting." They were objects of today (a PA horn, a car speaker, a hi-fi cabinet). The rule that follows: an object in Roda's own set is one a 1920s room could hold, or is drawn as that decade would have drawn it. 2797 goes on with period objects: D the swan-neck horn loudspeaker of 1920s radio sets on a stepped foot, E the gramophone with its horn, F the cone loudspeaker (a disc on a stepped foot). The battery again, the same hour: "it is better, but now looks as a water tank. If we try to reuse your more blocky design - make it emulate a 9v battery instead", with a picture. So the battery is a 9-volt block standing at an angle, its two snaps on top, filled up its front to the charge; the round cell is out. Then, on D to F and the 9-volt: "none of them are even remotely close to acceptable. for the 9v battery, you just turned your model (which was rejected because it was blocky) - how is that an improvement?" (it was not: the same loose box, turned, with its far edges running the wrong way), and "D-F does not work as small icons at all. they look like space artillery cannons". So the depth drawings as I made them are not taken: objects in depth carry too many edges at 24 px, and mine were not well constructed. 2796 and 2797 are closed unanswered. Then: "Pick an entirely new art direction for icon design suggestions. surprise me." 2798 claimed 12 Dec 2026 (same page): the inline line, every stroke drawn as a thin double line, as in art deco inline lettering and as Roda's own ornament already is (2723); flat, familiar pictures, values lit as before; A take it, B not this. Turned down at once: "how on earth can you be cheeky enough to call a double line a new direction?" It was not one: the same pictures with another stroke, the mistake of 2790 again. 2798 withdrawn. What counts as a direction, from this: a different way of building the picture, never a different line around the same picture. 2799 claimed 12 Dec 2026 (same page; the last number of the range): lamps, each icon made of small lamps on a grid as on a 1920s theatre sign, the amount shown by how many are lit; a first sample of six icons; A go on with it, B not this. 2799 was never shown: the owner closed the work first, 12 Dec 2026: "If the thin-drawn version of todays icons are finished, we are done here." So the outcome of 2790-2799 is today's set, redrawn thin; no other direction was taken, and 2792, 2793, 2794, 2796, 2797, 2798 and 2799 are closed without an answer. What stands: 2795B (an arrow in the menu bar, on the clock's line, opens and closes the rail's panel; pins are for windows), the clock as the rail's topmost line, a camera for the screen grabber, one half-and-half sign for light and dark. The thin set exists as mockups on the decision page only; it is not built, and it must be drawn at final size, pixel aligned per scaling, when it is. Built the same day ("build the thin set"), as far as it goes without the rail: today's drawings keep their shapes and take one line of 1.1 DIP (`IconLine` in Roda.Common) on the menu bar (both sides, the folder buttons included), the taskbar's glyphs and close cross, and the action centre's icons. The desktop build only; RodaPE keeps the lines it had. Not done: the 16-grid menu bar icons are still shown 1.4 times as large (the line is divided to match), so they are thinner but not yet redrawn at final size on whole pixels; the Programs menu's icons are untouched; the 60 DIP rail, the arrow of 2795B and the camera are not built. Not seen running: it compiles in both builds and the tests pass, but nobody has looked at it on a screen yet. Then made sharp ("Yes, redraw them"): `IconLine.Sharpen` puts the enlargement into the drawing itself (no LayoutTransform), moves every point to a whole screen pixel and makes the line a whole number of pixels (1 up to 150 %, 2 from 175 %), at the scaling of the screen the icon is on, and again when the window moves to another screen. It covers the left-side menu bar icons and folder buttons (1.4 times) and every unstretched icon marked thin in XAML (clock, keyboard, network, sound, search, the taskbar's glyphs). Icons that are stretched to fit (the action centre's own, the screen grabber, the action centre button) are thin but not set on pixels. Checked on rendered pictures at 100 % and 175 %, before beside after; still not seen in a running Roda. Light and dark keeps one sign that shows both, half light and half dark, as today, and does not change with the mode: a sun in light mode and a moon in dark was also turned down (the owner: "Did you replace the dark/light icon with a sun icon? so light/light? how is that helping legibility?"). Still open: the borderline and pointer-leave behaviour with the arrow, and 2792-2794. Second round on the same page: 2792 is now 0, A or B only (M withdrawn, unanswered); B keeps the 45° cuts, the stepped fan and the upright cell, takes cut waves for sound, and shares the sun and moon, the timer ring and the pin with A. 2793 and 2794 unchanged. The screen grabber is a camera, in both lines (the owner, the same round: "everyone knows what a camera does, the new box in box is hard to read for a novice"). Not answered yet; nothing built. The Roda wheel, 12 Dec 2026, chosen from today's and two new ones drawn side by side ("a"): rim and spokes both in the thin line, built on whole screen pixels (`WheelMark`). From here the icons go one group at a time, each shown and approved before it is committed.
2800-2809 emulators in the Games room, Spoke-Otium (claimed 12 Dec 2026, branch claude/otium-emulators; ROADMAP section 3ao; 2800-2806 asked there; all answered 12 Dec 2026: 2800D (ares; RetroArch skipped until further notice, a Later line), 2801A, 2802A (set aside with RetroArch), 2803A, 2804A, 2805C then B (a library of their own, a shelf per console inside it), 2806A (no trial); mockups for 2805 on the page https://claude.ai/artifact/WWfFmxVSBR29m716NiZC8g, outside the repo; 2807-2809 free).
2810-2869 Roda as the shell: failing gracefully and the minimum part that is always left (claimed 12 Dec 2026, branch claude/shell-robustness-design-74fd81; `docs/shell-robustness.md`, ROADMAP section 3ap (first written as 3an, then 3ao: the second icon set and the Games room's emulators took those letters on main the same day); 2800-2809 is claimed by the Games room's emulators on its own branch). 2810-2819 are the questions for the owner (2810-2817 used; all answered 12 Dec 2026 through a picker in the session that started the review: 2810A 2811A 2812A 2813A 2814A 2815A 2816A 2817A, the direction only, no mockups seen yet; pages with mockups still come before the rescue panel, safe mode's line, the marks and the "Presenting" switch are built); 2820-2869 are the work cards (2820-2854 used; next free 2855), in build order: those that build an answer are decided with it, the rest are fixes proposed by the review.
2870-2879 the PC's screens inside an incoming remote desktop session: each missing screen a desktop with the next free number, the main one shown, the others through the desktop button (claimed 12 Dec 2026, branch claude/incoming-session-screens; page https://claude.ai/artifact/4gCT9DtCQq92wMd2N8tu2W; the owner: "I want them to have unique numbers, and it will only give me main. I can pick the others through the desktop chooser"; answered in chat 12 Dec 2026: "2870A · 2871A (Hover the live screens on the left on mouseover) · 2872– · 2873A"; 2872 withdrawn: the code had settled it, a number is always one of Windows' desktops (494) and a missing screen takes the next free one; confirmed by the owner the same day; ROADMAP section 3aa; next free 2874). Widens 1812C.
2910-2937 the Machines panel: the Machines menu rebuilt as a panel in the Programs menu's form, the New machine window, and connections out and in (claimed 13 Dec 2026 as 2874-2901 on branch claude/machines-panel-cards, moved to 2910-2937 on merge with main because 2880-2909 were taken, each old number plus 36 with the letters kept; the mapping is in ROADMAP section 3aq, "Old numbers"; three decision pages outside the repository were answered with the old numbers: 2875A-2879A, 2881A, 2882A, 2883A-2897A with 2891 plus RDP and 2893D, 2898B, 2899D, 2900A, 2901B, now 2911A-2915A, 2917A, 2918A, 2919A-2933A with 2927 plus RDP and 2929D, 2934B, 2935D, 2936A, 2937B; 2910 closed by 2929D and 2916 by the owner's rule; 2938 and up free).
2880-2889 see-through system menus: the ground between and under the Programs menu's category boxes, and the other system menus with it (claimed 12 Dec 2026, branch claude/menu-glass-decision; the owner: "the system menu has these huge swatches of colour if there are empty categories. should these be glass seethrough?"; page https://claude.ai/artifact/LPqY5KbfagYB3fkkNPwf5C; 2880-2882 asked there, all answered 12 Dec 2026: 2880A 2881A 2882A, see ROADMAP beside 1878B; next free in it 2883).
2890-2899 mouse and keyboard devices (Logitech's HID++ through OpenLogi.net, MIT), an item beside the keyboard layout item, and a clearer keyboard layout item (claimed 12 Dec 2026 as 2880-2889, which the see-through menus' claim above had taken first; renumbered 13 Dec 2026, so the owner's answer "2880C · 2881B · 2882A" reads 2890C · 2891B · 2892A; branch claude/mouse-keyboard-devices; page https://claude.ai/artifact/SoKWo1bhjt1a9YPWPrNBbb, outside the repo; the owner: "We can probably add this next to the language chooser" and, of today's keyboard layout item, "This is not very legible" and "the format is broader than the other icons"). 2890 the keyboard layout item's look, 2891 the devices item's icon, 2892 what its pop-up holds in the first version. First round, 12 Dec 2026: the first mouse (a narrow upright capsule with a split from its tip) was turned down for its shape, and redrawn broad and blunt with the wheel between the buttons; 2891C, the same mouse turned, added. On 2890B: "The keyboard on a key is good, but it needs to have depth to read as a key", so the key is drawn in depth: its top face inside a shaded skirt, deeper at the front, lit from above. Answered 13 Dec 2026: **2890C · 2891B · 2892A**. The owner, second round: "The key option does not work" (2890B, even in depth) and, of the broad redrawn mouse, "worse than the penis. Put penis back. You are stuck in flatland." So 2891B is the first mouse (the narrow capsule), filled from the bottom to the charge; later the same day, "the quick mouse fix is dropping the horisontal line": the crossbar between the buttons is gone, only the split from the tip stays. No more icon rounds on this. Built on the branch: 2890C (`KeyboardLayoutMenu`, the desktop build: the keyboard on the 24 grid, no code on the bar); 2891B/2892A as `MouseMenu` + `LogitechDevices` (a movable object, `BarObject.Mouse`, in the panel by default, hidden while no Logitech device answers; the pop-up: battery, speed, free-spinning wheel, which computer; while Logi Options+, G HUB or Logitech Options runs Roda changes nothing and offers "Let Roda look after them"). Not tried on a real device.
2900-2909 design & usability cohesion pass (claimed 13 Dec 2026 as 2880-2889 on branch code-review/phases-1-2-3, renumbered to 2900-2909 on merge with main after see-through menus took 2880-2889 and mouse/keyboard took 2890-2899, so the owner's answer "2880A · 2881A · 2882B · 2883A · 2884A" reads **2900A · 2901A · 2902B · 2903A · 2904A**: 2900A window bar buttons gently raised at rest, brighter on hover, sunken when pressed; 2901A cut corners and double lines across remaining surfaces including Centre Search, Volume flyout, edge panels, menus, dialogs and Settings; 2902B Alt+Space Centre Search plain-word commands without mandatory leading space + quiet 3-line cheatsheet; 2903A accent colour for active/focus/running/actions only, headings stay bold plain text; 2904A Roda Settings resizable with sidebar filter, themed top Restart banner and raised buttons; all built 13 Dec 2026; next free 2905).
2940-2949 Spoke-Quadrum first slice and OpenUU reuse (claimed 13 Dec 2026 as 2910-2919 on branch claude/spoke-quadrum-slice1, renumbered +30 to 2940-2949 on merge with main after the Machines panel claimed 2910-2937; page roda-quadrum-slice1, outside the repo; answered 13 Dec 2026, all recommended: 2910A-2915A now read 2940A 2941A 2942A 2943A 2944A 2945A; ROADMAP section 3aa; next free 2946). Updates 2575D (OpenUU MIT replaces AGPL RustDesk in the Windows Home VM probe).
2950-2959 the rail's clock on the top bar and the stopwatch in the clock card (claimed 13 Dec 2026 on branch claude/rail-pin-clock-grey-233f96, after main's 2940-2949; page "Roda: the clock on the top bar", outside the repository; answered 13 Dec 2026: 2950 the time at the corner in the menu bar clock's own format (Settings' TimeFormat), no week ("please respect the time settings we already had for the taskbar time/date"), the open panel's top line holding only it; 2951 the pin in the rail's top cell the time left ("a nice place to put the pin"); 2952A the timers as the clock card's fourth state; 2953B the rail's stopwatch only while something is going; built 13 Dec 2026; next free 2954).
2970-2989 the Machines panel's open design points after slices 1 to 3 (claimed 13 Dec 2026 as 2950-2969 on branch claude/machines-panel-slice4, renumbered +20 on merge with main after the rail's clock took 2950-2959; page roda-machines-slice4, outside the repository, which still shows the old numbers: his answers 2950B 2951B 2952B 2953A 2954A 2955A 2956A 2957A 2958A 2959B 2960A 2961A now read 2970B 2971B 2972B 2973A 2974A 2975A 2976A 2977A 2978A 2979B 2980A 2981A; asked: Edit mode, small buttons, databases as Outgoing lines, box colours, the File transfer box; next free 2982).
2990-2999 Roda's own clipboard history (ROADMAP 1643A, local-only, selectively ported from Jeric-X/SyncClipboard MIT without SharpHook/Magick.NET, CSV-first storage in RodaFolder; claimed 13 Dec 2026 as 2920-2929 on branch clipboard-history, renumbered +70 to 2990-2999 on merge with main after Machines panel claimed 2910-2937 and slice 4 took 2970-2989; page `roda-clipboard-decisions.html`, outside the repo, which shows the old numbers: the owner's answers 2920A-2927A now read **2990A · 2991A · 2992A · 2993A · 2994A · 2995A · 2996A · 2997A**: 2990A pop-up at pointer/centre + movable rail/bar icon `BarObject.Clipboard`, 2991A `Win+V` default via `HotKeyManager` editable in Settings with taken-key notice, 2992A click/Enter copies & pastes directly with visible Copy button and Shift+Enter copy-only, 2993A Text + Images + Copied Files/Folders, 2994A plain RFC-4180 `history.csv` + `blobs/` in `RodaFolder.Clipboard` written atomically with `.bak` recovery, 2995A 200 items / 30 days cap with pinned items protected and Undo bar on Delete/Clear all, 2996A honour Windows privacy flags + skip KeePass/KeePassXC/Bitwarden/1Password by default, 2997A desktop build only `#if !RODAPE`; built 13 Dec 2026 in `src/Roda.Clipboard`, `src/Roda.Clipboard.Tests`, `src/Roda.MenuBarExtensions/Clipboard`, `src/Roda/SettingsClipboardPanel.cs`, plus hardened existing Roda clipboard writes with retries and lock-holder diagnostics; 2998-2999 free).
3000-3009 the Places, Machines and Settings menus as horizontal blocks: titled boxes side by side in columns, as the Programs menu's sections and the Roda menu's answer of 13 Dec 2026 (claimed 13 Dec 2026 as 2910-2919 on branch claude/stoic-wiles-5ddcb2, moved three times on merges with main, which had taken each range first (2938-2947, then 2990-2999, now 3000-3009), each first number plus 90 with the letters kept; the page and the answers below use the old numbers; the owner: "We want to do horisontal block menus for Documents, Machines and Windows Settings"; 3000 (was 2910) the Places menu, 3001 (2911) the Machines menu, 3002 (2912) the Settings menu, 3003 (2913) the Places menu's name; page https://claude.ai/artifact/FanVRGvFgqNaVmmZgesaZc, outside the repo; next free 3004). Answered 13 Dec 2026: "2910A, but music video and pictures folders are generally not used much, if at all. We need a box from 2910B, sorted by date of all the most recent user files. We would also like to see subfolders, and their size if possible", "2913A"; 2911 goes to another session ("we are letting another session do this"); 2912 not answered then. So 3000A (changed) and 3003A; 3001 is answered by the Machines panel above; 3002 was answered on 14 Dec 2026 (see 3080-3089 below). See ROADMAP 3ar.
3010-3019 the Roda settings window, cleared up under MSJW (claimed 13 Dec 2026, branch claude/menus-cleanup-decision; page https://claude.ai/artifact/Y6xE5jgvurJ1CHif2QwV8K, outside the repo; the owner on its tabs: "This is where insanity lives"; 3010 where a setting lives, 3011 Roda and its parts, 3012 how Roda starts, 3013 the expert lines; next free 3014). Answered on the page 13 Dec 2026: "3010A · 3011A · 3012A · 3013A", all the recommended ones: each part keeps its own settings on its right-click and Roda settings keeps five pages down the left side (Look, Keys, Starting Roda, Roda and its parts, AI); Spokes and Updates are one page with Roda as its first row; "When you sign in" is one choice in three cards with Roda's folder under it; the expert lines go, Roda decides, and only the developer channel stays. The page's "Handled in code" list is part of the answer. ROADMAP section 3as.
3020-3029 the setup's pages and the Roda menu, cleared up under MSJW (claimed 13 Dec 2026 as 2900-2909 on branch claude/menus-cleanup-decision, renumbered +120 the same day because main's design & usability cohesion pass had 2900-2909 and the horizontal block menus 3000-3009; page https://claude.ai/artifact/PjBQzx7gSao9m5aGStv2pw, outside the repo, which still shows the old numbers: 3020 what the setup asks, 3021 the Start-menu folder, 3022 what the Roda menu holds, 3023 where the power commands live, 3024 how a Roda update is shown). Answered on the page 13 Dec 2026: "2900A · 2901A · 2902B · 2903A · 2904A", now 3020A 3021A 3022B 3023A 3024A (not the cohesion pass's answer of the same letters), then changed the same day: "Give me back the Tools and This PC boxes, but put them in horisontally, like the program menu instead of vertically". So the Roda menu is the Roda card (3022B) as a band across the top, then boxes filled evenly into two columns: Roda (Roda settings, What is where, Exit) and Tools (Find files, Run, Task Manager) on the left, This PC (Lock, Sleep, Hibernate when the PC can, Sign out, Restart, Shut down) on the right, each column's last box stretched so both end on one line; the power commands are in the lower-right corner as well (3023A widened). Check for updates, Spokes, Windows Settings and Control Panel stay out of the menu. Next free 3025.
3030-3031 TailRemote in the Machines panel and its ideas for Quadrum's host (claimed 13 Dec 2026, branch claude/tailremote-line; talked through in chat, no page; the owner: "Do a, add b to the roadmap": 3030A built, 3031 in ROADMAP section 4).
3032-3039 a Wi-Fi scanner beside the network item: where it opens, what it shows, a suggested channel, which builds, own code or ManagedNativeWifi (MIT), keeping a scan; cards 3032-3039 (claimed 13 Dec 2026, branch claude/wifi-scanner; page "Roda: a Wi-Fi scanner", outside the repository; PichlerMartin/wifi-analyzer-visual-studio has no licence, so ideas only; answered 13 Dec 2026: 3032A 3033B 3034A 3035A 3036A 3037B, 3038B (chat, "B, follow the region"), 3039A (chat, "a"), ROADMAP section 3at; the range is used up).
3040-3049 Wi-Fi scanner follow-ups (claimed 13 Dec 2026, branch claude/wifi-scanner); 3040A maker names (chat; then "3040A": fetched at a button on the user's PC), 3041A a label per access point (chat, "a"), 3042A the window as tall as the list (chat, "a"); next free 3043.
3050-3059 Roda as the shell fails gracefully, what is seen on screen (claimed 14 Dec 2026, branches claude/shell-rescue-panel and after; page "Roda: shell fails gracefully, what is seen", outside the repository; answered 14 Dec 2026: 3050A the rescue panel with every button in view, three groups; 3051A touching the panel at all stops the half-minute count; 3052A safe mode's line at the right end of the menu bar, amber; 3053B safe mode shows a clock; 3054A a dot on the panel button's arrow, blue for an alert, red for an urgent one; 3055A "Presenting" as a button of its own beside Do not disturb; 3056A the developer channel's amber tag with words on the top bar; 3057A the owner's drafted words for the plain sentences; ROADMAP section 3ap; 3058 and 3059 are free).
3060-3069 the status panel's rail rebuilt after the test round of 14 Dec 2026 on 0.4.1035 (claimed 14 Dec 2026 as 3050-3059 on branch claude/rail-two-columns-f020dc, renumbered +10 on merge with main after the shell's rescue panel took 3050-3059; mockup "Roda rail: scrolling icon space", outside the repo; decided in chat 08:29-08:48, the owner: "Yes, build it"): 3060 the foot always gets its room, 3061 no gap (Windows' hidden doubles give their slot up), 3062 the program icons two side by side in a space with big chevrons, 3063 menus open to the left of the rail, 3064A chevrons only when the icons do not all fit, 3065A a balloon scrolls its icon into view and a changed icon out of view puts an amber dot on the chevron toward it ("A, both"), 3066 spare height shared evenly between the rail's items; next free 3067.
3070-3079 the low-disk alert's buttons (1769) point at a PEroxide-based view instead of Spoke-Generalmajor (claimed 14 Dec 2026, branch claude/disk-alert-peroxide, after 3060-3069 on the rail's branch; page "Roda: low disk, a PEroxide view", outside the repository; the owner, 14 Dec 2026: "Generalmajor is not the right tool to link to for cleaning up disks. We need another tool, something that uses peroxide"; and, while the page was being built: "if 'clean up space' cannot find peroxide, then it should tell the user/system so"; answered 14 Dec 2026: 3070B a small Roda window, "Free up space on C:", PEroxide's items biggest first with ticks; 3071B the biggest folders in the same window, but from Erlbon/gdu's lean export, not from Spoke-Indago ("We have a rebuild GDU that does that for us. Use that function instead."); 3072A a missing PEroxide (or gdu) is said, logged and fetched at once, with Stop; 3073B Windows asks for an administrator only at Clean; 3074A PEroxide's own default ticks; 3075-3079 are free).
3080-3089 the Settings menu as horizontal blocks, the rest of card 3002 (claimed 14 Dec 2026, branch claude/settings-menu-blocks-07de59; 3002 itself, first asked on the page above as 2912 and never answered, keeps its number and is the first card; 3080-3086 are the further cards; page "Roda: the Settings menu in blocks", outside the repo; asked 14 Dec 2026; answered 14 Dec 2026, every answer the page's recommendation: 3002A 3080A 3081A 3082B 3083B 3084A 3085B 3086A, recorded in ROADMAP section 3ar under "The Settings menu"; built 14 Dec 2026 on the same branch (the owner: "Yes, build it"), not run live; 3087-3089 free). Note: branch claude/agy-ui (not in main) uses 3004-3007 for the Antigravity job form, inside the blocks range 3000-3009, so 3004-3009 are not free; the next number to claim after this one is 3090.
3090-3099 the Programs menu's Add button and the Program updates window: the button's name, the Install window's shape, rows and list, the updates window's rows (claimed 14 Dec 2026, branch claude/magical-greider-8d77f3; page "Roda: the Programs menu's Add button and the Program updates window", outside the repo; the owner, 14 Dec 2026: the "Add" button "should have a different name to inform users what it actually does"; its window "is so much worse than the code from w11ppi we came from"; asked 14 Dec 2026; answered 14 Dec 2026: 3090A 3091B 3092A 3093A 3094A, with Hold moved into a caret on Update, recorded in ROADMAP section 3ae; 3090 name, 3091 shape, 3092 rows, 3093 how many programs, 3094 the updates window's rows; not built yet; 3095-3099 free).
3100-3109 the graphical clock menu behind a left-click on the time (claimed 14 Dec 2026, branch feat/corner-clock-right-click; built on branch feat/clock-menu as 3100, ROADMAP 3au; 3101-3109 free; the owner, 14 Dec 2026: a left-click offers two choices, Roda's clock menu or Windows' date and time settings; "The menu as is is fugly, and the clocks are really nice. So we need a nice graphical menu that adjust things as soon as we adapt." Page outside the repo).
3110-3112 the Garrio chat engine (Spoke-Garrio, SoMe), decided 15 Dec 2026 on the page "Garrio engine" (outside the repo): 3110B Roda starts the engine if it is not running and finds the running one again; the engine survives a Roda restart and ends at logoff or on "Stop Garrio"; 3111B secrets sit in Windows credential storage, per user, never in a settings file; 3112B history is kept locally as zip archives of CSV files, encrypted with a key the user makes (a blank password means unencrypted, after a warning and a confirm). Claimed 16 Dec 2026, branch claude/garrio-engine-client-0629d5. Roda's half of 3110B (the client, start-or-find, reconnect) is built there as `Roda.Common/Garrio`, see `docs/garrio-engine-contract.md`; 3111B and 3112B are the engine's and the room's, not built on Roda's side; 3113-3119 free.
3120-3129 the status panel's top-right corner: how the time strip and the clock card share their edges, and the space between the panel and the windows beside it (claimed 15 Dec 2026, no branch yet; the owner, 15 Dec 2026, from two screenshots: "the divider space, strip against the edge is important"; page "Roda: the clock strip and the status panel's edges", outside the repo; 3120 the strip against the card, 3121 the gap beside the rail; answered 15 Dec 2026, both the page's recommendation: 3120B the strip's ground spans the whole content column while the panel is open, the time stays put, closed it is as today; 3121B Roda keeps 8 dip free beside the rail (closed) and beside the panel (pinned); built in pull request 273 (15 Dec 2026), then tested live and reversed by the owner on 16 Dec 2026 ("It look stupid. Can we please make them flush"): windows end flush against the rail and the pinned panel again, the gap is removed. 3122-3129 the rail's four groups and which buttons it needs: the bottom line's system plates (3123, Restart with Shut down in the Power button's popup, answered in chat 15 Dec 2026: "Clicking the power button should give us a popup (Shutdown / restart)"), one button for the switches, what the closed rail shows, Roda's tools, the group marks, reordering, the foot (claimed 15 Dec 2026, branch claude/rail-groups-3122; the owner, 15 Dec 2026: "we want to group the rail icons by function", "let us be sensible of what buttons we really need, and how they can be combined"; page "Roda: grouping the rail, and which buttons it needs", outside the repo; asked 15 Dec 2026; answered so far on the page, 15 Dec 2026: 3122D, 3124C, 3129B ("We will do an empty place, same as above, which we filled with the pin."; asked after, left empty), and 3123B in chat; the owner on 3124C, 15 Dec 2026: "presenting mode should automatically trigger do not disturb"; 3126A ("I think we need access to all the tools"); open, to be discussed later (the owner, 15 Dec 2026, on the clipboard manager: "there is some issues with clipboard manager ... One of the big ones, is that it steals the clicks that should have gone to the pane"); 3127A (a thin double line between the groups); 3128A (an item moves only inside its own group); the owner on 3125, 15 Dec 2026: "In general, a red blinking slowly dot is fine for presentation mode" (not yet an answer to the card); 3125C "for now" (Do not disturb: the button turns amber; Presenting: a red dot that blinks slowly; the owner: "We might revisit if the bell is the best choice"); all cards 3122-3129 are now answered; built on branch claude/rail-groups-3122 (15 Dec 2026): the four groups with the thin double line, Power as a window in the screen's corner with Restart and Shut down, Sleep and Sign out on the open panel's bottom line, one state button with three levels (off, Do not disturb amber, Presenting a slowly blinking red dot), the struck bell as placeholder; not run live); next free 3130; 3110-3112 are the Garrio notes' and were not seen on any remote branch).
3132-3139 the rail's hardware group (Wi-Fi, Volume, Battery, Bluetooth, Brightness, Mouse and keyboard): the battery ring, the mouse and keyboard rings, the Bluetooth, Brightness and airplane-mode controls (claimed 15 Dec 2026, branch claude/rail-rings-3132; the owner, 15 Dec 2026; page "Roda: the rail's hardware group", outside the repo; the labels 3130 and 3131 were used in code and pull requests 275 and 276 for decided work, so they are not questions; answered 15 Dec 2026: 3132A the ring for this PC's battery too, a dark outline while it charges, nothing animated; 3133C no number on the rail, the percent in the tooltip (replaces the 14 Dec "status above or beneath" for the battery; in the menu bar the number stays beside the ring); 3134B amber at 20 % or less, red at 10 % or less; 3135B one ring per mouse or keyboard device, and the keyboard ring opens Roda's keyboard settings on a press, kept apart from the mouse (the owner: "It makes sense to keep them separated"); 3136A the Bluetooth button opens a flyout: the on/off switch, the connected devices, a link to Windows' Bluetooth settings; 3137A the Brightness flyout has a slider per screen and "All screens" when there is more than one; 3138A the wheel over the Brightness button changes the brightness, 2 % a notch and 1 % with Shift; 3139B airplane mode is a row in the Wi-Fi flyout; built so far (branch claude/rail-rings-3132): 3132A, 3133C, 3134B for the PC battery (the ring, BatteryRing.cs, theme keys RodaBarBatteryWarn and RodaBarBatteryLow in all five themes), not run live; 3135B built on branch claude/rail-device-rings-3135 (MouseMenu.cs: one ring per mouse or keyboard that answers, a mouse ring opens the pop-up (MouseFlyout), a keyboard ring opens Roda's Keys page; not run live); 3136A built on branch claude/rail-bluetooth-3136 (BluetoothMenu.cs and BluetoothFlyout: shown only with a Bluetooth radio, switch, connected devices, link to Windows; not run live); 3137A and 3138A built on branch claude/rail-brightness-3137 (BrightnessMenu.cs and BrightnessFlyout.cs: hidden while no screen answers, a slider per screen and All screens, the wheel 2 % or 1 % with Shift; not run live, setting a level never tried on a real screen); 3139B built on branch claude/rail-airplane-3139 (a switch row in the Wi-Fi flyout; the undocumented switch was never tried on Windows, a refusal opens Windows' airplane mode page); decided, not built: none of 3132-3139; next free 3140).
3170-3179 Argus as a Spoke and the task manager candidates (claimed 16 Dec 2026, branch claude/topbar-meter; page "Roda: Argus as a Spoke, what to cut", outside the repo; answered 16 Dec 2026, every answer the recommendation, see ROADMAP 3aw). 3180-3189 the CPU and RAM item on the menu bar (claimed 16 Dec 2026, branch claude/topbar-meter; page "Roda: a small CPU and RAM form on the top bar", outside the repo; 3180-3185 answered 16 Dec 2026, every answer the recommendation, built in this branch, see ROADMAP 3av; next free 3186 in that range). Both ranges were used on their pages before they were claimed here; written down now. 3190-3199 the change board (claimed 16 Dec 2026, branch claude/change-board; page "change-board", outside the repo; 3190-3197 answered 16 Dec 2026: 3190B 3191B 3192A 3193A 3194A 3195B 3196A 3197B, see ROADMAP 3ax; next free 3198 in that range).
3140-3149 the status panel's alert cards: collapsible, smaller right-aligned buttons, the category in the bottom-left corner, the clock and the headline on the top line (claimed 16 Dec 2026, branch claude/alert-cards-3140; the owner, 16 Dec 2026: "we need to make them collapsible, and we want the buttons to take less space and be right-aligned. Please put the category on the bottom left corner. Upper line takes clock and headline."; page "Roda: alert cards", outside the repo; 3140 which cards start open, 3141 whether the fold is remembered, 3142 a Fold all link; mockup shown 16 Dec 2026; answered 16 Dec 2026, every answer the page's recommendation: 3140B only urgent (red) cards start open, the rest folded to their line; 3141A a fold is forgotten when the panel closes; 3142A no Fold all link; built 16 Dec 2026 on the same branch (the owner: "Build it now"), not run live; 3143-3149 free).
3150-3159 one template for every flyout menu on the rail and the menu bar (claimed 16 Dec 2026, branch claude/strange-neumann-c83d9e; the owner, 16 Dec 2026: "none of the menus that fly out on the rail menu are using the same template. I want a mockup of the best possible menu, and that written down as instructions to use to change all the menus. Also remember that we can send most of these to the top menu bar, so the menus needs to survive being opened beneath as well."; page "Roda rail menus: one template", outside the repo; 3150 title strip, 3151 rows, 3152 foot and buttons, 3153 a click on another icon, 3154 menu height, 3155 the clipboard window; answered 16 Dec 2026, every answer A: 3150A every menu has a title strip (Volume and Brightness too), 3151A one row chrome (flat, thin line, lit under the pointer; contents as built), 3152A one button look in an optional foot band, 3153A one click on another icon closes the menu and the icon acts, 3154A one height rule (content, up to 70 % of the screen, body scrolls), 3155A the clipboard history takes the shell at 380; scope: the shell only, each menu's own parts stay as built; NOT built (the owner: "you will not build this, only add to the roadmap"; "I do not trust your taste. The mockups are not doing it for me"), a new mockup drawn from the real menus comes before any build; 3156-3159 free).
3160-3163 the program title as the desktop name on the top bar (claimed 15 Dec 2026, branch claude/hungry-engelbart-1dd24b; the owner: "where it says desktop 1 today, and Claude next to it, I want the program title to be the name of the desktop. We still have the desktop number to identify it, and that leaves the right part to place hardware icons on."; page "Roda: the program title as the desktop name", outside the repo; answered 15 Dec 2026, every answer the recommendation: 3160A the desktop button's name part shows the program in front, and the desktop's own name while none is (the separate bold program item on the right is gone; the right half is for hardware icons), 3161A the text is the program's own name, the window title is the tooltip, 3162A a click on the name part opens the window menu, a click on the coin, dots or arrows opens the desktop list, the wheel changes desktop anywhere on the button, 3163B the name part has a fixed width of 150 DIP, cut with an ellipsis; **built** in PR for this branch, code `src/Roda.MenuBar/DesktopMenu.cs`, `FrontProgramMenu.cs`; the desktop's real name stays Windows' own and is never overwritten; the setting "Program in front" keeps its tick and now means "the program in front is the name part")
3230-3239 the UI for Garrio's history key: where it lives, first ask, how the key is made, password rule, lost-key notice, change, blank key, wrong key, forget, state words (claimed 16 Dec 2026, branch claude/garrio-key-ui-411e9d; page "Roda: Garrio's history key", outside the repo; answered 16 Dec 2026 (pasted by the owner in the Garrio engine session, every answer the page's recommendation): 3230A 3231B 3232C 3233B 3234B 3235A 3236A 3237A 3238A 3239B; built on the same branch, ROADMAP section 3z's Garrio row; 3231B and 3237A (alerts) are built but not attached until the SoMe room makes a GarrioClient).
3220-3229 the Startup list window (claimed 16 Dec 2026, branch claude/startup-window-decisions; page "startup-window", outside the repo, which numbered 3220-3226 as 3190-3196 (first numbered 3210-3216, which the battery disc took) by mistake; answered 16 Dec 2026: 3220A 3221A 3222B 3223B 3224B 3225B 3226A, see ROADMAP 3ay; next free 3227 in that range).
3200-3209 the rail under the menu bar (claimed 16 Dec 2026, branch claude/rail-under-bar; the owner, 16 Dec 2026, in chat, with mockups in a page outside the repo; 3200 the rail starts directly under the menu bar and the pin moves down one spot to be its first spot, always there; 3201 the menu bar's arrow goes (with Roda's panel running there is no button on the bar; the pin and the hot edge open and close the panel; unpinning leaves it open until the pointer has been away a moment); 3202 the time is a plate of its own on the rail's ground, with a line on its left and the menu bar's line under it, option 3 of the page's three ("neither of these are what I hoped for, but 3 is the least bad"); wider than the rail it grows to the left and the rail stays 60 DIP; built 16 Dec 2026, not run live; next free 3203).
3210-3214 the battery icon's circle in Metal light (claimed 16 Dec 2026, branch claude/battery-disc; the owner, 16 Dec 2026, in chat, mockups on a page outside the repo; 3210 in Metal light the rail's battery item is a full circle with a circular wipe in the charge's colour at 40 % over a faint grey circle (flat circle at 26 % was shown first, "I did want a circular wipe"), the battery on top with a white inside ("Did you remember to give the battery a white background inside the battery"), in place of the ring; charging draws a thin blue edge (my guess, not his); the other themes and the Logitech rings keep the ring; the theme key is RodaBarBatteryDiscTint, a theme without it draws the ring; built 16 Dec 2026, not run live. 28 Dec 2026: "A: All themes", so every theme draws the circle, the mouse and keyboard too, and the ring is gone from the code; "the colour is ghastly on green", page "roda-battery-colour", outside the repo, answered 3211A 3212C 3213A: sage #7FA383 for good charge in every theme, 60 % in Dark, Glass and Metal Dark (40 % in the light themes, 85 % in Wood Dark, as before), and there a dark outline on the white glyph (theme key RodaBarBatteryDiscLine); next free 3214).
3240-3249 the first SoMe room, the chat window for the Garrio engine (claimed 16 Dec 2026, branch claude/some-room-292566; page "some-room", outside the repo; 3230-3239 left free for the Garrio history key's UI page, which is another thread's; the room only leaves a marked place for it; answered 16 Dec 2026 as 3240A 3241A 3242A 3243A 3244A 3245A 3246A 3247B, every one the recommendation, relayed by another session; 3248-3249 free; ROADMAP section 5, Spoke-Garrio line).
3250-3259 the Spoke Manager for Garrio and for private or GPL Spokes (claimed 16 Dec 2026, branch claude/spoke-manager-9f0f24; page "spoke-manager-garrio", outside the repo; asked 3250-3254, next free 3255; answered 16 Dec 2026 as 3250B 3251A 3252A 3253A 3254 Keep as is, every one the page's recommendation, pasted by the owner in the Garrio engine-client session and relayed by it; built the same day; ROADMAP section 3ac, "The third slice").
3260-3269 the live picture when pointing at a window button on the bottom bar (claimed 14 Dec 2026 as 3090-3099 on branch claude/desktop-row-preview, with 2871A; renumbered on 16 Dec 2026 because main had taken those, and then 3230-3239 too; page https://claude.ai/artifact/LzyvNqK73S6sASmvCFy66Y, outside the repo; 3260 what the picture shows, 3261 when it appears; asked 14 Dec 2026; answered 16 Dec 2026, both the page's recommendation: 3260A the window's live picture above its button, 3261A after half a second, then at once along the bar; built 16 Dec 2026 on the same branch, tried in a test VM; next free 3262).
3270-3279 Windows notifications in the status panel (claimed 16 Dec 2026, branch claude/windows-toasts; page "roda-windows-toasts", outside the repo; answered 16 Dec 2026 as 3270A 3271C 3272B 3273A 3274B 3275A 3276B 3277B: dismissing syncs both ways, Roda hides Windows' own banners itself (experimental, off until ticked), normal alerts plus an urgent-apps list, all apps plus a leave-out list, the text kept across restarts in Roda's data folder, every toast already waiting is listed at start, an Open button starts the sending app, and a refusal gets a Settings line plus one alert; built the same day; 3278-3279 free).
3280-3289 one look for every icon on the status-panel rail and its menu-bar twins (claimed 16 Dec 2026, branch claude/rail-icon-standard; page "rail-icon-standard", outside the repo; answered 16 Dec 2026 as 3280D 3281C 3282A 3283A 3284A 3285A: each theme decides its hover and a theme that sets none gets raised, flat at rest with one optional plate key, accent glyph on the active plate when switched on, disabled dimmed to 45%, volume, battery and program icons get the same frame, the menu-bar twins use the same standard; built as `IconFrame` in Roda.Common, see docs/design.md section 6; the accent-glyph-with-bar hover is not built, no theme chooses it; 3286-3289 free).
3290-3299 Spoke-Indago finding duplicates, empty folders and broken files with czkawka_cli (ROADMAP section 5, 13 Dec 2026) (claimed 16 Dec 2026, branch claude/indago-czkawka-ddcb7a; the owner, 16 Dec 2026: "use the czkawka for the file searcher"; page "indago-czkawka", outside the repo; asked 3290-3296: which finders first, how czkawka_cli is fetched, where results show, where it starts, what removing does, which copies start ticked, where it looks; answered 16 Dec 2026 as 3290B 3291B 3292A 3293B 3294A 3295B 3296A, every answer the recommendation: duplicates, empty folders and broken files first (look-alike pictures later, with search by picture), czkawka_cli a Spoke Manager part from a release of ours (Erlbon/czkawka), a window of its own from RodaFind.exe, "Find duplicates..." in the Roda menu and a button in "Free up space", Recycle Bin only, every copy but the oldest ticked, the user's own folders; see ROADMAP section 5 under Spoke-Indago; 3297-3299 free).
3320-3329 the CSV/SQL client's first slice (3290-3299 were taken by the Indago duplicates page the same evening; 3300-3319 left free for the parallel threads): where it lives, its Spoke's name, where it opens, table names, layout, large results, export, the separator, which databases next, Oracle (claimed 16 Dec 2026, branch claude/csv-sql-client-f7d9e1; page "Roda: the CSV/SQL client, first slice", outside the repo; answered 16 Dec 2026 as 3320C 3321A 3322A ("B on the roadmap") 3323A 3324A 3325A 3326B 3327C 3328A 3329A, every one the recommendation; see ROADMAP 3az).
3330-3339 controllers in the Games room (claimed 16 Dec 2026, branch claude/games-pads-sdl3; asked in chat, no page; answered 16 Dec 2026 as 3330A SDL3 reads the pads, 3331A `SDL3.dll` comes with Roda; 17 Dec 2026 as 3332A Guide/PS or Select+Start leaves a game, 3333A B turns the Steam/Consoles switch; see ROADMAP 3ao; next free 3334).
3340-3349 ScummVM in the Games room (claimed 17 Dec 2026, branch claude/scummvm-cards; asked in chat, no page; answered 17 Dec 2026 as 3340A like ares, 3341A fetched from scummvm.org, checked; then 3342A GitHub's fingerprint is enough for a part without SHA256SUMS (ares); see ROADMAP 3ao; next free 3343). Built 17 Dec 2026, in main through Roda PR #371 and Spoke-Otium PR #4.
3350-3359 the CSV/SQL client's second slice, MSSQL and ODBC connections: how a server's rows arrive, joining a CSV with a server table, the connection dialog, where saved connections live, read-only, big results, the table list (claimed 17 Dec 2026, branch claude/quaero-mssql-odbc-808854; page "Spoke-Quaero: MSSQL and ODBC", outside the repo; first numbered 3330-3336 on the page, which clashed with the Games controllers claim above, and renumbered 3350-3356 the same day (first to 3340-3346, which the ScummVM claim took); answered 17 Dec 2026 as 3350A 3351B 3352A 3353A 3354A 3355C 3356A, every one the recommendation; built in Spoke-Quaero PR 2; ROADMAP section 3az; 3357-3359 free).
3360-3369 the CSV/SQL client's third slice, Snowflake, Databricks and .xlsx in (claimed 17 Dec 2026, branch claude/amazing-galileo-4c59ef; page "Spoke-Quaero: Snowflake, Databricks and .xlsx", outside the repo; answered 17 Dec 2026 as 3360A 3361A 3362A 3363A 3364A 3365A 3366A 3367B 3368B (every one the recommendation) and 3369B (Entra ID for SQL Server; command-line tokens not built); built in Spoke-Quaero PR 4 (merged) and released as v0.1.3 on 17 Dec 2026; ROADMAP section 3az).
3370-3379 the CSV/SQL client's fuller SQL window: query tabs, editor, history, tree, grid sorting, cancel, row editing, slicing (claimed 17 Dec 2026, branch claude/quaero-slice4; page "Spoke-Quaero: a fuller SQL window", outside the repo; questions 3370-3377; answered 17 Dec 2026 as 3370B 3371B 3372A 3373A 3374A 3375A 3376K 3377B, every one the recommendation; slice 1 built in Spoke-Quaero PR 6, 3371B and 3374A decided and not built; ROADMAP section 3az).
3400-3655 the code review of 17 Dec 2026 (all of Roda's own code at 9b0b5367, 256 cards; answered 17 Dec 2026: 187 Yes, 61 Later, 8 No, each card's answer in `docs/code-review-2026-12-17.md`). Decided, not built.
3660-3669 the info room on an old Android phone, fed to PhoneBox's agent (ROADMAP 3ba) (claimed 17 Dec 2026, branch claude/phonebox-info-room-abd26c; the owner, 17 Dec 2026: "A: Feed its agent"; page "Roda: the info room on an old phone", outside the repo; 3656-3659 left free after the code review's range; answered 17 Dec 2026 as 3660B 3661B 3662C 3663A 3664A 3665A 3666B 3667A, every one the recommendation, see ROADMAP 3ba; 3668C how PhoneBox's app gets onto the phone: a button in the Phone room only, never an offer (asked in chat 17 Dec 2026; first answered A, changed to C; branch claude/phonebox-app-onto-phone, see ROADMAP 3ba); next free 3669).
3380-3389 MIDI music for older games in the Games room (claimed 17 Dec 2026, branch claude/midi-old-games-3370; the owner, 17 Dec 2026: "modern midi support for older games"; page "Roda: MIDI music for older games", outside the repo, which numbered the cards 3370-3375: that claim was written on a branch after the Spoke-Quaero SQL window's claim of 3370-3379 above, so they were renumbered 3380-3385 the same day, letters and answers unchanged; answered 17 Dec 2026 as 3380A 3381C 3382A 3383A 3384A 3385A (on the page 3370A 3371C 3372A 3373A 3374A 3375A), every one the recommendation, see ROADMAP 3ao; 3380A 3382A 3385A built, in main through Roda PR #389 and Spoke-Otium PR #5 (17 Dec 2026), 3381C: GeneralUser GS as a part (fixed file and SHA-256 in the list, the owner "b for now") in main through Roda PR #398, 3383A and 3384A not built; 3386-3389 free).
3670-3679 DOS games in the Games room, the slice 3383A asked for: how DOS games are found, which program starts one, MT-32 or General MIDI per game, a game's own setup, CD and floppy images, a game's own settings (claimed 17 Dec 2026, branch claude/dos-games-3670; the owner, 17 Dec 2026: "Build DOS games now"; page "Roda: DOS games", outside the repo; answered 17 Dec 2026 as 3670A 3671A 3672A 3673A 3674A 3675A, every one the recommendation, see ROADMAP 3ao; built, in main through Roda PR #403 and Spoke-Otium PR #8 (17 Dec 2026); 3676-3679 free).
3680-3689 Snowflake and Databricks in Roda for notebook, console, CLI and AI users: the Data room, entries, places, CLI tools, AI hand-off (claimed 17 Dec 2026, branch claude/quaero-v015-records; the owner, 17 Dec 2026: "Mostly notebooks and the web consoles, also CLI and AI"; page "Snowflake and Databricks in Roda", outside the repo; answered 17 Dec 2026 as 3680B 3681C 3682B 3683A 3684B 3685A, then page "The Data room: two rows of tabs" as 3686B 3687B 3688B 3689A, see ROADMAP 3az; 3680B-3682B and 3686B-3689A built in slice 1 (Roda PR 427), 3683A and 3684B decided, not built; none free).
Threads: write your claim here before you use a number.
3830-3839 The power plan item on the rail: how it looks and how it is picked (3830), and where Keep awake sits (3831) (claimed 18 Dec 2026, branch claude/power-plan-icon-e47a20; the owner, 18 Dec 2026: "power plan icon", "I wanted a powerplan to keep the powertoys keep awake icon"; page "Roda: the power plan item", outside the repo; 3833 icon: K1 for the thin set, K3 for the coloured set, and K2, the Bakelite bar knob, liked and saved unbuilt as docs/power-plan-icon-k2.svg)
3840-3849 The Files menu's own folders: how the boxes are edited (3840), how a folder is added (3841), how a box is moved (3842), whether Recent is a box (3843), which folders feed Recent (3844), where the list lives (3845) (claimed 18 Dec 2026, branch feat/files-menu-folders; the owner, 18 Dec 2026: "We need to be able to reorganize this panels, add/remove new folders we want to have watched"; page "Files menu: arrange and watch your own folders", outside the repo, https://claude.ai/artifact/JHhHJdu2wWkpfTfKeb4YwH).
3850-3859 Spoke-Ego foundation and v1 boundaries: v1 scope (3850), encryption at rest (3851), caller verification (3852), non-account approvals (3853), 3n Code/AI room overlap (3854), interim Credential Manager migration (3855), backup/export (3856), licence and packaging (3857), default approval UX (3858) (claimed 19 Dec 2026, branch docs/spoke-ego-decisions; asked in chat; answered 19 Dec 2026 as 3850A 3851A 3852A 3853A 3854A 3855A 3856A 3857A 3858A, every one the recommendation, see ROADMAP section 3z; 3859 free).
3860-3869 Spoke-Ego UI (Phase 3): where the You/Ego view opens (3860), how items are listed (3861), first-use approval prompt window (3862), activity log presentation (3863), Work/Personal colour-coded profiles (3864), state when Ego is absent (3865) (claimed 20 Dec 2026, branch docs/spoke-ego-decisions; page spoke-ego-ui-decisions.html, outside the repo; Metal Light first; answered 20 Dec 2026 as 3860A 3861A 3862A 3863A 3864A 3865A, every one the recommendation, see ROADMAP section 3z; 3866-3869 free).
3870-3879 User phone backups in the Phone room (spun off from Effigi; everyday user backups, not forensic imaging): where Backup lives in the Phone room UI (3870), trigger (3871), default backup folder (3872), what is included by default (3873), zero-setup MTP fallback alongside ADB (3874), snapshot format, resumability and verification (3875), summary and upfront plain-English limits note (3876), future iPhone/iPad seam for candidate A7 (3877) (claimed 20 Dec 2026; page phone-backup-decisions.html, outside the repo; Metal Light first; answered 20 Dec 2026 as 3870A 3871A 3872A 3873A 3874A 3875A 3876A 3877A, every one the recommendation, see ROADMAP Milestone A; 3878-3879 free).
3880-3889 Balloons on the rail: how a program's balloon shows when its icon is on the status panel's rail (3880) (claimed 20 Dec 2026, branch claude/nervous-einstein-0a1aa6, PR 482; 3881-3889 are free). Decided by the owner, 20 Dec 2026: 3880B (listed in the status panel as an alert; built).
3890-3899 The menu bar's left half under the swapped status panel on a narrow screen: where Roda's buttons go (3890: A the bar is mirrored, B the buttons go on the rail, C the open panel starts under the menu bar; C recommended) (claimed 20 Dec 2026, branch claude/funny-herschel-dfc813; page https://claude.ai/artifact/TpB2nYwwKFaU8puW3Vgxni; answered 20 Dec 2026: 3890C, built on the same branch, see ROADMAP 3ab; it replaces 3120B's strip and 2950's otherwise empty top line while the menu bar lies along the top; 3891-3899 free). Next free 3900.
3910-3919 Web apps in the Programs menu: where they show (3910: A marked in the list, B a stop of its own on the slider, C the mark now and the stop when the slider is built; C recommended), where a web app opens (3911), what Roda offers ready-made (3912) (claimed 21 Dec 2026, branch docs/inspiration-everything-web-apps, PR 494; the owner, 21 Dec 2026: "We should at least think of a way to add web apps to the start menu. Either marking them or making a second tab"; page "Roda: web apps in the Programs menu", outside the repo; 3913-3919 free).
3920-3929 Roda and its parts: how the page looks (3920 the arrangement of the list, 3921 where Update all and Check now sit, 3922 what a part's row says, 3923 parts that are not installed, 3924 the developer channel and logs button) (claimed 21 Dec 2026, branch claude/parts-list-layout; the owner, 21 Dec 2026: the page is "very user unfriendly" and takes too much scrolling; page "Roda and its parts: layout decisions", outside the repo; answered 21 Dec 2026 as 3920A 3921A 3922A 3923A 3924A, every one the recommendation; built on the same branch in SettingsSpokesPanel.cs, SettingsUpdatesPanel.cs and SettingsUI.xaml: a bar pinned at the top, rows sorted updates first, two lines a part, "Add a part" for the rest, a closed Advanced fold; not yet seen in a running Roda; 3925-3929 free).
3930-3939 The desktop and screen menu: how the list shows screens and desktops (3930), where the tick and the room choices go (3931), rename and close (3932), what the icon shapes mean (3933, documentation only), the desktop picture beside the list (3934) (claimed 21 Dec 2026, branch claude/desktop-menu-tidy; the owner, 21 Dec 2026: "The screen menu seems like it can be optimized"; page "Roda: the desktop and screen menu", outside the repo; first numbered 3920-3924, renumbered because 3920-3929 were claimed by the parts-list thread). Answered 21 Dec 2026: 3930A, 3932D, 3934C, plus the fix for the tooltip lying over the open list; 3933 is a documentation item for the bigger Roda docs, which do not exist yet (the owner: the icon shapes have the number of points of the screen the desktop is assigned to); 3931 answered by him in text: rooms as a button on the screen's header line like 3932D, and the tick is a Roda settings option
3950-3959 Web games from Roda-Games in the Games room: where they sit (3950), what the tabs are called (3951), how the library shows them (3952), which games are in (3953), how they get onto the PC (3954) (claimed 21 Dec 2026, branch claude/web-games-decision; page "Roda: web games in the Games room", outside the repo, which numbered them 3930-3934 before the desktop menu's claim merged first; answered 21 Dec 2026, see ROADMAP 3bf; 3950B and 3951 replaced 23 Dec 2026 by one "Web Games" tab; 3955 the switch's colour in light themes; 3956-3959 free). 3940-3949 is claimed by the SoMe thread.
3970-3979 The Garrio window's top bar: where the word Garrio shows (3970), its minimise, maximise and close buttons (3971), how the message bubbles' corners are cut (3972), copying and deleting from a message bubble (3973) (claimed 22 Dec 2026, page "garrio-window-top-bar", outside the repo; answered 22 Dec 2026 as 3970B 3971C 3972B 3973B), then video and calls in Garrio: playing a video (3974), opening a photo or video larger (3975), where a video call shows (3976), what carries the call (3977) (claimed 22 Dec 2026, branch feat/garrio-media-calls, page "Garrio video and calls", outside the repo; answered 22 Dec 2026 as 3974A 3975A 3976A, and for 3977: each protocol's own video calls, built into Garrio, no web pages; video is played with ffmpeg; 3978-3979 are free).
3980-3989 Ideas from Vela for the Games room: Home menu over a running game (3980), play time and close game (3981), an account-free game page (3982), more store tabs (3983), controller extras (3984), layouts and themes with live preview (3985) (claimed 22 Dec 2026, branch docs/inspiration-vela; the owner, 22 Dec 2026: "can we use some inspiration from this project?" about github.com/novaprod/Vela; page "Roda: ideas from Vela", outside the repo; answered 22 Dec 2026 as 3980A 3981A 3982A 3983A 3984B 3985B, every one the recommendation, see ROADMAP section 3bd; 3986-3989 free).
3960-3969 Garrio's New chat: how you find a person to write to (3960) (claimed 21 Dec 2026, branch claude/funny-hermann-0d0945; 3961-3969 are free; 3950-3959 are claimed twice on other branches).
3940-3949 SoMe's screens for what Garrio's engine can now do with WhatsApp: sending a file (3940), writing a reply (3941), delivered and read marks on your own messages (3942), when the others see you have read (3943), showing as online while SoMe is open (3944), where online and typing show (3945), profile pictures (3946), groups and joining by link (3947), a group's members (3948), signing out (3949) (claimed 21 Dec 2026, branch claude/funny-hermann-0d0945; page "Roda: SoMe and WhatsApp", outside the repo, https://claude.ai/artifact/WjC5TVMSYmJtHLUKJWHcdY; Metal Light first; answered 21 Dec 2026 as 3940B 3941A 3942A 3943A 3944A 3945A 3946B 3947C 3948B 3949A, see ROADMAP "Decided, not built") (3940-3949 was claimed twice, on this branch and on main: say which page is meant.)
3940-3949 The Menu Bar settings page redesigned, not restyled: one place for what the bar shows (3940), how the page is divided (3941), how on/off settings look (3942), how the position and the swaps are picked (3943), help lines under settings (3944), a reset button (3945) (claimed 21 Dec 2026, branch claude/menubar-settings-look; the owner, 21 Dec 2026: "It doesn't even look like Roda", and about the first restyle "None of the big design flaws had been taken care of, it had just been wrapped in a slightly better look"; page "Menu Bar page: redesign decisions", outside the repo; answered 21 Dec 2026, every one the recommendation: 3940B 3941C 3942A 3943B 3944B 3945B, "Not convinced all of these will feel right, but better than today": the bar's items in one board (the Arrange window's board, names on the chips, drag along the bar, a click box), pinned on top, tabs Look / Screens / Colours, round switches, a small screen picture for the position and the two swaps, a help line only where the label is not enough, Reset to Roda's layout with Undo; built on the same branch; 3946-3949 free).

## Roda in Norwegian (built 7 Dec 2026, branch claude/language-6b3150)

The owner: "please finish translation or set default language to english for testing. this half-norwegian version is
driving me nuts". His settings file now says `"Language": "en_US"`, so every Roda here starts in English; Settings >
General > Language switches back (or `Roda.exe /ctl setting set name=Language value=nb_NO`, then a restart).
Builds on the Machines thread's texts.json (commit eae8fbe, copied unchanged into this branch: rebase drops it once
the Machines branch is in main). `AutoTranslate` (Roda.Common/Localization), installed first thing in
`RodaApplication.OnStartup`, puts every Roda element's plain texts (TextBlock text and runs, button and label content,
menu and group headers, tooltips, window titles) in the chosen language when it loads, and again when code changes
them while it is loaded. Bound texts are left alone. `AutoTranslate.Keep="True"` on a panel leaves everything in it as
it is. `TextsFile.Translate` tries the whole text, then without outer spaces, then texts with {0} places ("3 min ago"
finds "{0} min ago"), then line by line. texts.json "nb_NO" has 1,400 texts; "_keep" 500 that are not prose.
Answered 7 Dec 2026 (page roda-language\index.html): 2255A a new install starts in English
(`Settings.DefaultLanguage`), other languages only when picked; 2256A with his word: feature desktop = temaskjerm (en
temaskjerm, temaskjermen, temaskjermer; the owner: "feature in english is not just function, but also theme - that is the
meaning we will translate other languages to", so every language translates it as a theme screen; the English stays "feature desktop": "I like feature desktop"; each one is a "-skjerm" too: AI-skjermen,
medieskjermen, his yes on 7 Dec, adding "None of them sound great, however"); 2257B AI, not KI; 2258A skjermbilde for a still grab (skjermopptak is kept for
video); 2259A Logg; 2260A Avslutt for Shut down, Slå av for Turn off (as Hyper-V Manager); 2261B with his words: the
new-programs group = Nylig installert; 2262A Bløtkokt, Middels, Hardkokt; 2263A Arbeidernes dag; 2264B Alltid øverst;
2265A Visninger (clock faces); 2266B Shift; 2267B with his word: the Wi-Fi key = passordet; 2268B Hyper-V Quick Create
stays English; 2269 Keep as is ("Found files" in every language). The owner, 7 Dec: "one would think that someone
not-norwegian made some of the suggestions": prefer the plain word a Norwegian would say over a literal translation.
Not reached yet (need code): texts glued together in code ("_keep" value "fragment", about 100, among them
"half past {0}" in the word clock, where Norwegian "halv fire" names the next hour); texts bound from view models
(RodaBar's state tooltip, Find's column headers, which also serve as sort keys); message boxes and toasts outside WPF.

## Rules for the build (from the owner's standing instructions)

- He is the product owner: plain-text questions in chat, one point at a time, the question last in the turn, no popups.
  Batches of two or more lettered choices go on a decision page.
- Question numbers: 1780-1799 were reserved for this build (1780 used for the power strip; next free 1781). The
  reservation is kept in the Ianitor handover, which is not in this repo.
- Edit code containing backslashes with the editor tools, not heredocs or generated patch scripts. Run the build and the
  tests before every commit, and never gate a commit on a piped test run.
- Commit only files you changed and only with his go. Never push without his explicit yes.
- Public text: this repo is public. None of your wording goes into the README, docs shown on the site or release notes
  without his explicit yes to that exact wording.
- Never name anything of ours after Cairo. Never copy GPL/AGPL/LGPL code.
- Show him a screenshot or render of anything that changes what he sees.
- Every text the user sees comes in English and Norwegian (Bokmål), from 7 Dec 2026. Write the English in the code as
  usual; add the same English, exactly as written ({0}, {1} for the holes of a $"..." string), with its Norwegian to
  the "nb_NO" table in `src/Roda.Common/Localization/texts.json`. A text that is not shown as prose (a log line, a
  name, a value compared in code, search keywords) goes in the "_keep" table instead. `LanguageTests` in
  Roda.Settings.Tests fails and lists the file and line of every text that has neither. Use Microsoft's Norwegian
  Windows words (Innstillinger, Oppgavelinje, Skrivebord, Filutforsker...) and Roda's own (handlingssenteret,
  programlinjen, Roda-menyen). Roda shows the Norwegian by itself (`AutoTranslate`, below); a text bound from a view
  model is not reached by it: wrap that one in `DisplayString.Translate(...)`.
- Test runs share his settings file (`%LOCALAPPDATA%\Roda\settings.json`). `Language` is `en_US` there for testing
  (his request, 7 Dec 2026); do not change it back.

## How to build and test

```powershell
dotnet build "src\Roda.sln" -p:Platform=x64
dotnet build "src\Roda.sln" -p:Platform=x64 -p:RodaPE=true
Get-ChildItem src -Recurse -Filter *Tests.csproj | ForEach-Object { dotnet test $_.FullName }
```

Since the rename (6 Dec 2026, 1866A): the source folder is `src` (was `Cairo Desktop`), the solution `src\Roda.sln`, the
main project `src\Roda\Roda.csproj`; the x64 test build is `src\Roda\bin\x64\Debug\net10.0-windows\win-x64\Roda.exe`.

At the last commit all four ran clean. The RodaPE configuration (the `RODAPE` define) was not built; the new code is
behind `#if !RODAPE`, so it should not touch it, but check.

On 6 Dec 2026 (1803A-1808A, not yet committed): x64 (`-p:Platform=x64`), x86 and RodaPE (`-p:RodaPE=true`) built
clean; all five test projects passed (190 tests) with `DOTNET_ROLL_FORWARD=Major`.

## Driving Roda from a terminal or an AI assistant (1804A-1807A)

Never end Roda with Stop-Process or Task Manager while testing: that is a crash to Roda, and Explorer's taskbars stay
on auto-hide, and screens stay warm if Night light (4273A) was on, until the watchdog or the next start puts them back
(1807A; the screens' normal colours are in `night-light-note.json` in the data folder). End it cleanly:

```powershell
& "<path>\Roda.exe" /quit        # 0 ended, 2 not running, 3 did not end within 20 s
```

Starting Roda from an AI thread (9 Dec 2026, the owner: "Both, B and A"). A thread that started Roda from its own shell
killed it when the thread was archived (the app ends the thread's processes), and Explorer's taskbar was left on
auto-hide. Such a Roda also ran inside the Claude app's container, so its settings, logs and taskbar note went to the
app's private copy (`%LOCALAPPDATA%\Packages\Claude_...\LocalCache\Local\Roda`), where the owner's own Roda never sees them.
Since then a Roda started by anything but the shell's Explorer has Explorer start it again and ends at once
(ShellRelaunch.cs; logged in `Logs\roda-start.txt` of the starter's view). So:

- Start Roda with a plain `Start-Process "<path>\Roda.exe"`. Never `& $exe` or `Start-Process -Wait`, and never wait on
  the PID `Start-Process -PassThru` returns: that copy ends within a second. Find the running one with
  `Get-Process Roda` a few seconds later (its parent is Explorer).
- Never start it through `explorer.exe "<path>\Roda.exe"` in a build older than this change: that runs a short-lived
  explorer.exe in the thread's job, and Roda still dies with the thread.
- `/viashell=true` keeps a copy where it was started (a harness that must own the process). Such a copy dies with the
  thread and writes to the private copy, so quit it with `/quit` before the thread ends.
- A thread reading `%LOCALAPPDATA%\Roda` sees the private copy of a file wherever one exists, which hides the real file
  (tested 9 Dec 2026: the log and the taskbar note looked stale). To see Roda's real logs or settings, ask Roda through
  `/ctl`, or read them from a process outside the container.

The control channel needs "Developer tools" ticked (Roda Settings, Advanced) and a restart of Roda. Then:

```powershell
& "<path>\Roda.exe" /ctl status                  # pid, build, ready, screens, action centre state
& "<path>\Roda.exe" /ctl panel open              # open | close | pin | unpin | state
& "<path>\Roda.exe" /ctl alert post title=Hi message=Test colour=red
& "<path>\Roda.exe" /ctl appbar open             # the app bar: open | close | pin | unpin | state
& "<path>\Roda.exe" /ctl machines open           # the Machines menu: open | close | state (lines, machines, menuWindow
                                                 # for "picture window:<menuWindow>"); opening starts nothing
& "<path>\Roda.exe" /ctl timers open tab=timer egg=true   # the timers block: open [tab=timer|stopwatch|alarms|counts]
                                                 # [egg=true] | close | start length=8 name=... | stopwatch | lap | state.
                                                 # Running timers are saved (ClockTimerState): stop test ones before /quit
& "<path>\Roda.exe" /ctl picture panel           # panel | appbar | screen | screen:N | window:<hwnd> | rect:x,y,w,h
& "<path>\Roda.exe" /ctl log lines=50            # add errors=true for errors only
& "<path>\Roda.exe" /ctl setting get name=EnableDeveloperTools
```

Each prints one JSON line. In PowerShell, pipe it (`& $exe /ctl status | Out-String`): Roda.exe is a window
program, so without a pipe PowerShell neither waits for it nor shows the line. Exit codes: 0 ok, 1 error, 2 no channel (Roda not running, Developer tools off, or RodaPE).
Pictures go to `%TEMP%\Roda\pictures`. `picture` only captures Roda's own windows or a rectangle you name: do not
capture rectangles that hold other people's programs.

Roda.Mcp (`dev/Roda.Mcp`, net10, never shipped) offers the same as MCP tools, plus roda_build, roda_start,
roda_quit, roda_rebuild and roda_test. Claude Code starts it from the repository's `.mcp.json` after you approve the
"roda" server once.

## Counting what wakes an idle Roda (W10, 2697A; 11 Dec 2026)

An idle program should sleep. The wake-up counter (`src/Roda.Common/WakeTrace.cs`) tells what wakes Roda's UI thread
and how often. It is off by default and costs nothing then.

- Switch it on with an empty file `wake-trace.on` beside Roda.exe (a Roda started from a terminal restarts itself through
  Explorer and gets Explorer's environment, so an environment variable alone does not reach it), or with
  `RODA_WAKE_TRACE=1` where the environment does reach the process. Restart Roda.
- Every 20 seconds it writes one line to the log and to `wake-trace.txt` beside Roda.exe: posted and sent window
  messages, dispatcher jobs, and WinEvent callbacks, each per second, with the top sources named. A timer tick is a
  dispatcher job named after its handler (for example `ActionCentreHost.OnTick`). WinEvent hooks count themselves by
  name ("winevent ..."); a new hook should add one `WakeTrace.Count` line to its callback (a part without a reference
  to Roda.Common uses the `RodaWakeCount` entry of the app domain, as DesktopService does).
- Measure with the laptop idle, about a minute or more, and read the reports after the first one (the start-up work
  settles within a minute). Switch it off again by deleting the file.
- The limit for an idle Roda is in ROADMAP 3af. Check it with `dev/idle-check/Test-IdleRoda.ps1` before each release.
- The volume popup (11 Dec 2026, cards 887 and 888) follows Windows' own volume, mute, speaker and program events,
  with no timer. Its volume meter has one timer, 50 ms, that runs only while the popup is open (counted as
  "volume meter (popup open)"); closing the popup stops it. The idle Roda has no volume timer.
- Rules this work set: no timer under a second without a reason (use the control's own event, a WinEvent, or the
  strip's mouse-enter); a reason and a note in the log for every one that stays.
- A sent message is marked "by itself" (the UI thread called a Win32 function on one of its own windows, for example
  GetWindowTextLength) or "from outside" (another thread or program). Windows' hook flag is the other way round from
  its documentation; tested 14 Dec 2026 with 2000 messages sent from another process.
- 14 Dec 2026: the status panel's big clock glided at 20 a second while the panel was closed (the window stays shown
  for the rail, so the face counted as visible). Each redraw of the see-through panel is a location change to Windows,
  and each woke TitleBarPins into a full window scan that asked Roda's own windows for their title length (about 130 a
  second). Fixed three ways: the face is hidden while the panel is closed and its glide timer runs only while it is
  visible (BigFaceGlide); TitleBarPins acts on a covering surface's location change only when its rectangle changed;
  the window scan skips Roda's own windows before asking for a title. The glide timer that stays (20 a second, 30 for
  the Skeleton) runs only while a face is on the screen: the hands glide (the owner, 9 Dec 2026). The keyboard layout's
  700 ms check stays only in RodaPE, where the code is on the bar; the desktop reads the layout when the tooltip or
  the list opens.
3950-3959 Icon groups on the Menu Bar page and groups the user makes (claimed 21 Dec 2026, branch claude/menubar-settings-look; page "menubar-groups", outside the repo; answered 21 Dec 2026 as 3950A 3951A 3952A, all my recommendations; decided, not built): 3950A on the page a group is a name over a thin double line, then its icons, as in the Arrange window; a click on the name opens a box with Move left and Move right and a drag on the name moves the whole group. 3951A the user can add own groups next to the four of Roda (Hardware, Tools, Program icons, Alerts): a "New group" button, a name, drag items in; Roda four keep their names and cannot be deleted; deleting an own group sends its items to the group before it; an empty group is kept. 3952A groups hold on the menu bar too: the same groups and the same double line, so an item sits on the bar inside its group. Applied from rules without a card: every action is a visible button, Reset to Roda layout puts the groups back with Undo, group names go through AutoTranslate.
3960-3969 The task manager window: where the list lives (3960), tasks and subtasks (3961), columns and sorting (3962), ending a task gently or by force (3963), guarding against the wrong task (3964), access denied (3965), the admin prompt (3966), which prompt (3967), the Windows Task Manager button (3968) (claimed 21 Dec 2026, branch claude/task-manager-menu; page "roda-task-manager", outside the repo; answered 21 Dec 2026: 3960A 3961A 3962A 3963A 3964A 3965A 3966C 3967A 3968A, decided, first slice built, the rest not; see ROADMAP 3bc; 3969 free).

4200-4201 the microphone and camera sign (claimed 23 Dec 2026, branch claude/mic-camera-sign; page mic-camera-mockup, outside the repo; answered the same night as 4200B 4201B): 4200B recording red in every theme, 4201B the thin line only, as the rest of the bar's icons. Built.
4210-4219 one home for the load and the busiest programs (claimed 23 Dec 2026, branch feat/tasks-live-bars; mockups drawn in the chat, no page; answered the same day): 4210 only the Tasks menu remains, its icon three live bars, 4211 busiest by disk, 4212 reordering the left side's menus (built on branch feat/reorder-left-menus, its place in the Arrange window 4217A: a row of its own), 4213-4215 the Tasks window's look, graphs and groups, 4216 groups of one's own. See ROADMAP 3bc.
4220-4223 the Programs menu: wider columns, Edit at the lower right, the Install page, web apps by address (claimed 23 Dec 2026, branch fix/programs-menu-move-keeps-open; mockups drawn in the chat, no page; answered the same day, "Build it"). See ROADMAP 3bb.
4224-4229 a ScummVM game's music and sound effects in the Games room, listed and played without unpacking (claimed 23 Dec 2026, branch claude/scummvm-music; page "Roda: a game's music", outside the repo): 4224 where the list opens, 4225 music and effects, 4226 playlists. Answered the same day: 4224A 4225A 4226A, "add your suggestions". See ROADMAP 3bg.
4230-4239 "Get apps" from F-Droid in the Android room (2669A) and WineDroid's fdroid commands (2653C): the way in (4230), how search results look (4231), what shows before a search (4232), updates to the apps (4233), apps that may not work here (4234), apps F-Droid warns about (4235) (claimed 23 Dec 2026, branch claude/get-apps; page "plans-page", outside the repo; answered the same day): 4230A a line at the foot of the room (the owner: "Either we write "Get apps from F-Droid" , or Get apps leads into a short menu with F-Droid on it, and we can add further sources later."), 4231A rows, 4232A the recently updated apps, 4233A updates by themselves once a day, with a tick to turn it off, 4234A a warning, and they can still be fetched, 4235A shown with F-Droid's warning. Not built yet.
4240-4249 a running Android app docked in the program panel (2664C; claimed 24 Dec 2026, branch claude/docked-android-apps; page "android-docked-windows", outside the repo): 4240 the panel's width with an app docked, 4241 what happens when the panel slides away, 4242 an app set to Tablet size, 4243 where the list of apps goes, 4244 an app started from the Start menu or a file. Answered 24 Dec 2026, all A (the owner: "4240A 4241A 4242A 4243A 4244A", then "Build it now"): 4240A the panel's width follows the room's height as for the phone's screen (this changes 2665A's fixed 440), 4241A a docked app hides with the panel and keeps running, 4242A a Tablet-size app opens in its own window unless docked from its menu, 4243A the app takes the room with a thin line above it ("All apps", "Open in its own window", "Stop"), 4244A a start from the Start menu or a file is not docked. See ROADMAP 2664C and the Docked apps table. 4245-4249 free.
4250-4279 open code for the whole Windows desktop, from the GitHub crawl of 24 Dec 2026 (claimed 24 Dec 2026, branch claude/github-crawl-claim; pages "roda-github-crawl", outside the repo: a map of 213 desktop parts and the questions; answered the same day): the emoji panel (4270), a keyboard on the screen (4271), speech (4272), night light (4273), the admin tools (4274), the firewall (4275), screens and saved sets (4276), printers (4277), leftovers after an uninstall (4278), touchpad swipes (4279), frames per second in games (4250), Remote Desktop on IronRDP (4251), the reader for text in pictures (4252), eleven new ideas for the desktop (4253-4263), a window kept in sight (4264), buttons in the window preview (4265), WinRust (4266), where the map lives (4267), what is built first (4268). A to all of them, except 4271B, 4275B, 4250B, 4263K and 4266B. For 4270A the pictures are Noto Emoji's line version in its thinnest weight, not the coloured set. 4268A: the emoji panel, night light, printers and a window kept in sight come first. 4270 to 4279 were asked as 4240 to 4249 on the page, and moved because the line above had those numbers first. See ROADMAP 3bh.
4281 the four faults next to 4280 in the switches and choices (claimed 24 Dec 2026, branch claude/switches-screen-reader; the owner: "Fix all four"; nothing to ask). Built.
4282-4289 the Spoke for the administration tools, card 4274A: its name (4282), its repository (4283), how administrator rights are asked for (4284), the window's shape (4285), how it gets onto a PC (4286), what the Services page does in its first version (4287), what the Events page does in its first version (4288) (claimed 24 Dec 2026, branch claude/admin-tools-spoke; page "roda-admin-tools", outside the repo; 4289 free).
4290 the screen reader fault of 4281 in the rest of Roda (claimed 24 Dec 2026, branch claude/screen-reader-rest; the owner: "Fix all of Roda"; nothing to ask). Built.
4291-4302 the changes the administration tools Spoke may make to the PC, card 4274A, with 4289 from the claim above: tasks (4289 run now, end, disable, enable; 4291 delete; 4292 make and edit; 4293 show all tasks), devices (4294 disable and enable; 4295 uninstall; 4296 update or roll back a driver; 4297 scan for changes), registry (4298 edit, new, rename; 4299 delete; 4300 import; 4301 favourites; 4302 permissions) (claimed 25 Dec 2026, branch claude/aedilis-claim-changes; page "aedilis-next-pages", outside the repo; none answered yet).
4310-4318 the open choices of the built cards 4254A, 4260A, 4262A, 4275B, 4276A, 4278A and of the Startup list's administrator step (claimed 25 Dec 2026, one branch per answer; a decision page outside the repo; answered 25 Dec 2026 as 4310K 4311A 4312A 4313A 4314A 4315A 4316A 4317A 4318A): 4310 Ego's window that opens by itself, 4311 "Draw its place again" in rooms by hand, 4312 firewall rules somebody else made, 4313 a switch for the folder strip beside Open and Save boxes, 4314-4315 the Startup list's administrator step and what it writes down, 4316 screens off and on, 4317 leftovers without a tick, 4318 delete for good from the quarantine; 4319-4326 older cards whose text leaves something open (claimed 25 Dec 2026; a decision page outside the repo; answered 25 Dec 2026 as 4319C 4320A 4321A 4322A 4323A 4324A 4325A 4326K): 4319 where a USB stick and the other drives are reached, 4320 "Most used" in the Programs menu (878), 4321 an overview on Win+Tab (484), 4322 which program icons start in a room (3700A), 4323 the start-up screen (1864A), 4324 programming tools in the Code room (2530A), 4325 icons in the Power tools menu, 4326 Windows' banners while the status panel is open (2361A); 4327 free.
4330-4341 the choices of look the design review of 24 Dec 2026 left open (claimed 25 Dec 2026, branch claude/choices-of-look; a decision page outside the repo; answered the same day as A on all twelve, the owner: "Go with your recommendations on all twelve and build them"): grey text in the seven themes (4330), alert colours in the light themes (4331), the keyboard's frame (4332), hover texts (4333), the chosen line in a list (4334), the button to press now (4335), headings of boxes in menus (4336), text sizes (4337), Glass over something light (4338), Wood Dark's pictures on brass (4339) and the wood of its buttons (4340), the time on the other screens (4341); 4342-4349 free then. What each A is: `docs/design.md`, sections 4 to 6.
4342-4349 the tape and CD deck in the Media room (claimed 26 Dec 2026, branch claude/media-deck; a decision page outside the repo; answered the same day, see ROADMAP 3bh).
4350-4359 a graphical app in front of ImageMagick, for pictures (the owner, 26 Dec 2026: "I think we can just frontend that and have a "free" graphical app"): where it lives (4350), the shape of its window (4351), what the first version does (4352), where the copies go (4353), how ImageMagick arrives (4354), which files it opens (4355), its name (4356) (claimed 26 Dec 2026, branch claude/imagemagick-gui-bef356; a decision page outside the repo; answered the same day as 4350A 4351A 4352C 4353A 4354A 4355C 4356B, so the app is Spoke-Imaguncula; 4357-4359 free).
4360-4369 a speaker for each program in the volume popup, after a look at AudioFork (claimed 26 Dec 2026, branch claude/sound-per-program; the owner, 26 Dec 2026: "New feature session - sound control audiofork?"; page "Roda: a speaker for each program", outside the repo): where you see and pick a program's speaker (4360), what happens when that speaker is unplugged (4361), a speaker for a whole room, 1971B (4362), the microphone in the same popup (4363); answered the same day as 4360A 4361A 4362A 4363A: `docs/ROADMAP.md`, 3ag; 4364-4369 free.
4370-4379 a PDF program of our own, away from Effingo (the owner, 26 Dec 2026: "I would ideally like to keep PDF out of the graphics department, and more in the document department", then "We probably have to make our own pdf place. perhaps use NOPS as a starting point?"; NOPS is read as NAPS2): where it lives (4370), the shape of its window (4371), what the first version does (4372), what signing means (4373), what it builds on (4374), what happens to your file (4375), its name (4376) (claimed 26 Dec 2026, branch claude/pdf-place; a decision page outside the repo; answered the same day as 4370A 4371A 4372A 4373A 4374A 4375A, and for the name, 4376, his own: Perdifficile, so the program is Spoke-Perdifficile; 4377-4379 free). 4350-4359 are claimed on the branch claude/imagemagick-gui-bef356.
4380 the mobile hotspot, GAP-6.6 (claimed 27 Dec 2026, branch claude/mobile-hotspot; asked in chat after a look at Virtual Router; the owner, 27 Dec 2026: "Build the switch"): 4380A, built on the same branch.
4381 the window bar's buttons in your own order, by dragging (claimed 27 Dec 2026, branch claude/window-bar-reorder; asked in chat; the owner, 27 Dec 2026: "Build it"): 4381A, built on the same branch.
4386-4392 a room in a window (2531A, 2532A) and a machine on its own desktop (1782B): one row or two at the top (4386), where it is opened (4387), web pages and data (4388), one window or several of a kind (4389), its button on the window bar (4390), its cross (4391), what Connect does with a machine (4392) (claimed 27 Dec 2026, branch claude/room-in-a-window; a decision page outside the repo, asked there as 4376-4382 and renumbered by adding 10; answered the same day as 4376A 4377A 4378C 4379A 4380A 4381A 4382A). See ROADMAP section 6. In the code: `FeatureDesktopHost.RoomWindows.cs`, `RoomWindow.cs`; for tests `featuredesktops action=make screen=window kind=media`, then `screen=window:media`.
4400-4402 showing which projects power Roda (the owner, 26 Dec 2026: "I am thinking of seperate downloads as an additional way to actually show what is beneath the hood - to show visibility, and also let the user know which projects are powering this. Just claiming it is all roda is not going to fly in 2026."): where a project is named while you use it (4400), where the whole list is (4401), ffmpeg as a download of its own (4402) (claimed 27 Dec 2026, branch claude/open-boxes-5b8113; a decision page outside the repo; answered the same day as 4400A, 4401A with the maker's plates of 4400B, 4402A; built on the same branch: `CreditLine`, `BuiltOnWindow.cs`, the list `Projects/projects.json`, and the row `ffmpeg` in `spokes.json`. Left of 4402A: a Garrio without ffmpeg in it, which needs this Roda released first and its own oldest Roda raised to that version).
4410-4412 how a change of screens should look, after the smoother redraws (pull request 810): what is seen while Roda moves its parts (4410), how the bars and programs come back (4411), how the bars leave for a full-screen program (4412) (claimed 28 Dec 2026, branch claude/screen-change-look; a decision page outside the repo; answered the same day, 4410A 4411A 4412A, and built).
4413-4420 speaking to the PC and having text read aloud (4272A), before it is built: the name (4413), whether its repository is open from the first day (4414), the keys (4415), where its button is (4416), what is seen while you speak (4417), how it knows the language (4418), a Norwegian voice (4419), where espeak-ng comes from (4420) (claimed 29 Dec 2026, branch claude/enuntio; a decision page outside the repo; answered the same day with A for all eight, and built: Spoke-Enuntio; the answers stand in ROADMAP.md under the table with 4272A).
4421-4425 captions of what the PC plays (the rest of 4272A): the speech model (4421), what they are of (4422), where they stand (4423), how they are turned on (4424), their language (4425) (claimed 29 Dec 2026, branch claude/captions; a decision page outside the repo; answered the same day: 4421C, 4422A, 4423B, 4424A, 4425A; they stand in ROADMAP.md under 4272A).
4430-4435 a newer feel for the change board (the owner, 29 Dec 2026: "How can we make it feel more modern?"; claimed 29 Dec 2026, branch claude/board-look; page "Change board: a newer feel", outside the repo): cards (4430), the top of the window (4431), a card's details (4432), a card that cannot be released yet (4433), the window's size (4434), finding a card (4435). Answered 30 Dec 2026 as 4430A 4431A 4432A 4433A 4434A 4435A, all the recommendations; built on the same branch.
4430-4439 Compitum, the Code room's window for AI command line tools: how a folder is chosen (4430), the message box (4431), how the Code room opens it (4432) (claimed 30 Dec 2026; page "Compitum: three choices", outside the repo; answered 30 Dec 2026: 4430A New session shows recent folders and the tools in one panel, 4431A the message box grows and Shift+Enter makes a new line, 4432B a Compitum button on the Code bar; 4433-4439 free).
(4430-4432 were claimed twice, by the change board and by Compitum, on branches that did not see each other: name the subject with the number.)
4440-4451 the gaps in Quadrum: the clipboard in a Quadrum session (4440) and in VNC (4441), files (4442), several screens (4443), actual size (4444), the mouse pointer (4445), asking first (4446), view only (4447), who is connected (4448), a start window (4449), sharing from Roda (4450), what is built first (4451) (claimed 30 Dec 2026, branch claude/quadrum-gaps; page "Quadrum: the gaps", outside the repo; answered 30 Dec 2026: 4440A 4441B 4442B 4443A 4444A 4445A 4446B 4447A 4448B 4449B 4450B 4451B, in ROADMAP section 3aa).

4452 one framework for the windows and controls of Roda and all its Spokes (claimed 30 Dec 2026, branch claude/quadrum-gaps; decided in chat the same day: required, 4452A, in ROADMAP section 3aa).
4460-4465 what is left of 4452A: who draws the title bar (4460), its shape (4461), a pin in it (4462), the message window (4463), one scroll bar (4464), Fruor's colours (4465) (claimed 31 Dec 2026, branch claude/title-bar-choices; page "Roda: title bars, messages, scroll bar", outside the repo; answered the same day as 4460A 4461A 4462A 4463A 4464A 4465K: Roda draws the title bar, a bar of its own 35 high with a pin, small messages, the slim scroll bar in Roda too; Fruor keeps its own colours, which the owner had already said: do not ask again).
4453-4454 the window frame of Roda and its Spokes, the frame part of 4452A: its shape (4453), and where a program's own buttons stand (4454) (the owner, 31 Dec 2026: "we can look at the window frame"; claimed 31 Dec 2026, branch claude/window-frame; a decision page outside the repo). Answered 31 Dec 2026: 4453A, the full bar; 4454A ("Keep 4454A", after a try in Imaguncula and Perdifficile). Fruor is left out (the owner, the same day: "Fruor is a special case. Please do not touch it unduly").
4470-4479 where the Linux machines made in Kiri show in the Machines menu (4470) (the owner, 2 Jan 2027: "Show me a mockup"; claimed 2 Jan 2027, branch feature/kiri-machines; mockups drawn in the chat, no page; answered the same day, "Put them with the virtual machines, build it"): 4470A. Built on the same branch, see ROADMAP 3r.
