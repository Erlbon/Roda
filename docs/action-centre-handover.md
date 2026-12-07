# Action centre: build handover (5 Dec 2026)

For whoever continues the build, on another machine or in a fresh session. Read this first, then
`docs/action-centre-design.md` (Erlend's decisions in his own words, cards 1760-1780), `docs/ROADMAP.md` section 3f
(build status line) and `docs/action-centre-survey.md` (ideas from other shells; GPL/AGPL/LGPL code is never copied,
ideas only; dunst is BSD-3 and may be ported with a notice).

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
  switch and the places in the settings file (`ActionCentrePinned`, `ActionCentreDoNotDisturb`,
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

- **Slice 4, Windows notifications (1764, 1305):** `UserNotificationListener` needs the user's permission and may refuse
  an unpackaged app. Check this on the Windows 11 VM before promising it. Erlend runs the VM; do not touch RodaPE
  images, and never move the laptop's running Hyper-V machines (the only Hyper-V rule: other Hyper-V and admin work
  is fine).
- A real CPU temperature: Windows only gives a plain program the ACPI thermal zone (28 C on Erlend's laptop, probably
  not the CPU package). A true reading needs a hardware driver (LibreHardwareMonitor, admin). Decided: leave it for later.
- Screen sharing detection (do-not-disturb treats it like fullscreen, but nothing detects it; urgent alerts during
  screen sharing were never confirmed by Erlend).
- History kept across restarts (it is in memory only).
- A settings page for the per-alert "may toast over a fullscreen app" rule (fixed in code: on for disk red and CPU red,
  off for the rest) and for the thresholds.
- Sound effects: Later (1766).
- Panel and menu texts are English only, not in the language tables.
- Bluetooth (891) and brightness (892) do not exist yet; they show as dimmed stand-ins that move like the others.

## Defaults chosen without asking (confirm with Erlend)

- Disk checks fixed drives only, not USB sticks (card 1769 said "all drives").
- Urgent alerts toast over fullscreen only where the alert's own rule allows it (disk red, CPU red).
- Windows Update shows one alert at a time: failed (red) beats restart needed (blue) beats updates waiting (yellow).
- CPU: 85 C itself counts as red (his words left it open).

## Decisions after this handover (6 Dec 2026)

Answered on decision pages; never ask these again.

- 1781A Accipio talks to Roda over a JSON channel in Accipio. 1782B Hyper-V and WSL first (1791 VirtualBox and 1792
  VMware on the roadmap, Later). 1783 ship x64 and x86; ARM64 dropped. (Corrected 6 Dec: RodaPE is
  x64 only. Ianitor builds 64-bit Windows PE, which cannot run 32-bit programs; the old "RodaPE needs x86" was wrong.)
  **Replaced 6 Dec by Erlend in chat: "drop x86 and arm64".** Roda is 64-bit only, the plain build included; the x86
  and ARM64 platforms, publish profiles and installer scripts are gone. Also his: "I don't think github should be
  building anything of Roda before we release a build": the GitHub build, WinGet and Dependabot files are removed and
  GitHub Actions stays switched off for the repo. Build and test locally. 1790A Accipio and Roda stay
  separate programs. 1793A roadmap wording approved.
- 1784C the disk alert watches fixed drives and USB disks, not network drives (replaces the "fixed only" default above).
- 1785B every red alert may toast over a fullscreen program (replaces the disk-red/CPU-red-only default above).
- 1786A one Windows Update alert: failed beats restart needed beats waiting. 1787A 85 C counts as red.
- 1788A commit, no push. 1789C test the 64-bit build only.
- 1794C one look for the menu bar, the action centre and RodaBar: solid navy with the thin line on the inner edge.
  Erlend: "keep a see-through theme in mind for all three later", so all three take their colours from the same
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

Idea from Erlend (6 Dec 2026), for the next decision page: Roda signs in as another user on the same machine, in
another window or on another virtual desktop. Windows 10/11 (not multi-session editions) allows one interactive user
at a time, so the options are programs run as the other user in this session, a Hyper-V VM signed in as them (near
1782B), or Windows Sandbox.

Idea from Erlend (6 Dec 2026), for the next decision page: remote desktop (RDP, VNC and similar) built into the shell,
"more and more a prerequisite for work". Questions to put: how deep (a list of saved connections that opens the
Windows client, or sessions shown inside Roda's own windows through the Windows RDP control); which protocols in the
first build (RDP only, or VNC too: many VNC clients are GPL, so only an MIT/BSD library or our own code); outgoing only,
or also letting others in; where it lives (menu, app bar, action centre). It meets the sign-in idea above: a session
in a VM or on another machine can be shown the same way.

Idea from Erlend (6 Dec 2026), for the next decision page: each virtual desktop gets an icon whose shape has as many
edges or corners as the desktop's number: 1 a point, 2 a line, 3 a triangle, 4 a square, 5 a pentagon, 6 a hexagon;
"after 6, you need to be creative". Roda has no virtual-desktop code yet (494 is Later; 1782B puts each VM on its own
desktop). Open points for the page: what 7 and up look like, since a heptagon and an octagon look alike at 16 px (one
idea: stars, which keep the count of points: 7 a seven-pointed star, 8 two crossed squares, 9 three triangles, 10 two
pentagons, 12 two hexagons; neutral alternatives: the polygon with a small number inside, or that many dots on a ring);
where the icons show (menu bar, app bar, Alt+Tab, the desktop switcher); and drawn mockups at real size before anything
is built. Erlend flagged (not ruled out; "the logic is sound") that some stars carry religious or political meaning,
for example two crossed squares; the page should show this beside the mockups so he can weigh it.

Answers of 6 Dec 2026 on the virtual-desktop icons (page C:\Temp\Claude\roda-desktops; real-size drawings in its
index.html and numbers.html):
- 1822C the current desktop's icon filled, the others as outlines.
- 1823B past 6, the polygon with its number inside (stars, dots and plain polygons cannot be told apart at 16 px from
  about 9 up). Erlend: "the first six should also have a number then, to make it same across the board. But are they
  visible at low resolutions?" Drawn at real size: not at 16 px (digits 2-3 px tall, the 3 in the triangle nearly
  gone); readable at 20 px from 4 to 12, the 3 just about. So every icon, 1 to 12, carries its number.
- 1826A desktop icons are 20 px in the menu bar and the app bar (the app bar's lines grow from 16 to 24 px); the menu
  bar stays 29 px.
- 1827A 1 is a small circle with the 1 inside, 2 a line with the 2 above it; 3-12 the polygon with its number inside.
- 1824B icons in the menu bar (the current desktop; click for the list) and in the app bar beside each open program.
- 1825A built with the virtual-desktop work (494), which the Machines menu (1782B) brings forward; Windows' desktop
  interface changes between builds, so test it on the VM's build first.

Answers of 6 Dec 2026 on programs per desktop and names (page C:\Temp\Claude\roda-desktop-apps), with Erlend's words:
- Erlend's intention, above all the cards: "Roda needs to be able to rename all desktops on its own, so we can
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
- 1848A+B (Erlend: "A and B - why is that not a seperate option?") the name beside the icon in the menu bar, cut short
  when long, the full name on hover, and in the list of desktops.
- 1849A a machine's desktop starts with the machine's Roda name and closes with the machine; read with the intention
  above: it can be renamed in Roda like any desktop, and once renamed it keeps that name instead of following the
  machine's.

Answers of 6 Dec 2026 on wallpaper and signing in (page C:\Temp\Claude\roda-wallpaper-logon), with Erlend's notes in
his words. Found in the code first: beside Explorer, Roda draws no wallpaper (Explorer does); as the shell, Roda draws
one picture over the rectangle around all screens (Cairo's TODO "multiple monitor backgrounds"), reads only the one
Windows `Wallpaper` value, and offers no solid colour; desktop icons sit on the main screen only; Windows' virtual
desktops live in Explorer, so as the shell there are almost certainly none (VM test to confirm). The sign-in page,
lock screen and Ctrl+Alt+Del are Windows' own (Winlogon, LogonUI); Roda starts after sign-in.
- 1850B Roda's own wallpaper page, the same in both modes: beside Explorer Roda hands the choice to Windows, as the
  shell it draws it; changes made in Windows Settings are read back (one set of choices).
- 1851C same picture on every screen (each fitted), a picture per screen picked on a drawing of the screens, or span.
- 1852A a desktop may have its own wallpaper with 1851's choices; none = the main wallpaper; beside Explorer Windows'
  limit applies (one picture per desktop). Erlend: "I think we should offer colour tinting and desktop stamping with
  information, like the w11ppi tool does (which I want to integrate in Roda, probably together with LHW)." (w11ppi is
  `D:\Dev\w11ppi`: its wallpaper rotator and the info panel on the wallpaper. Note: w11ppi is GPL-3.0; Erlend is its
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
  user on the PC whose shell is Roda (today only the uninstalling user: the others would get a black screen).
- 1860C after the first sign-in as the shell, a "Keep Roda as your shell?" box: no answer within 60 s and Explorer
  starts now and is the shell again from the next sign-in; plus a lasting action-centre alert saying how to get back.
- 1861B Roda also starts Store apps' start-up tasks (honouring the switches in Settings and Task Manager) and runs
  Active Setup at sign-in as Explorer would. Erlend: "We want to look VERY closely on Active Setup. I think it contains
  all the things we have written in the Roda readme that we do not want." That list is on Roda's web page
  (erlbon.github.io/roda: "What it deliberately does not do" and the "Not wanted" rows: ads, suggested apps, web
  results and Copilot in search, news, weather and widgets, an account to sign in to, telemetry), not in README.md.
  So: survey what Active Setup would run on the VM, checked against that list, before Roda runs any of it.
- 1862C as the shell, virtual desktops only beside Explorer first (machines open as windows on the one desktop, the
  desktop icons hidden); Roda's own desktops for shell mode later, using the safety journal (1308).
- 1863B a short first VM round on the logon basics: switch on, sign in, Shift, the watchdog and the ways back; start-up
  programs, Store apps' tasks and Active Setup; wallpaper on each screen; whether virtual desktops exist; whether
  Windows Settings' Personalisation and Lock screen pages work; sign out, restart, shut down. Then the long list.
- 1865A (page C:\Temp\Claude\roda-3k) the roadmap gets section 3k (1850-1864) exactly as shown on the page; the Later
  line "492 wallpaper and icons across screens" goes, and a Later line for the wallpaper tint and information stamp
  (1852) comes in.
- Rename Cairo Desktop to Roda (6 Dec 2026; B = everything people see and the code; page C:\Temp\Claude\roda-rename,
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
the panel and toasts). Added on Erlend's word: "Roda.exe /quit" (QuitSignal.cs), because killing Roda left Explorer's
taskbars on auto-hide (restored by hand to his saved "always show").

Answers of 6 Dec 2026 (page C:\Temp\Claude\roda-devtools):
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

Answers of 6 Dec 2026 (page C:\Temp\Claude\roda-1809), with Erlend's notes in his words:
- 1809C sign in as another user: "Run as another user..." for programs now (right-click in the app bar and the
  launcher; Windows asks for the password, Roda never sees it), and a VM signed in as the other user through the
  machines menu (1782B). Erlend: "Remember that other windows versions allow several people logged into one instance."
  So on editions that allow several sessions (Windows Server with Remote Desktop Services, Windows 10/11 Enterprise
  multi-session), a second user's session on the same machine can be opened over remote desktop and shown like a VM.
  Detect the edition; on Pro/Home only "Run as another user" and VMs.
  Agreed with Erlend 6 Dec ("perfectly acceptable"): Roda detects whether this machine allows several sessions,
  whatever the reason (Server, Enterprise multi-session, or a termsrv.dll patch or RDP Wrapper the user applied
  themselves) and then offers the second user's session in a window. Roda never patches termsrv.dll or ships RDP
  Wrapper: the Pro/Home licence allows one user at a time, antivirus flags it as a hacking tool, Windows updates
  break it (risky for 1812C), and it changes a protected system file.
- 1810C remote desktop: a saved-connections list that opens Windows' own Remote Desktop program now; sessions inside
  Roda's own windows next. Passwords in Windows' Credential Manager only. Erlend: "I want the remote desktop interface
  to be similar, if not a part of the VM interface."
- 1811B RDP and SSH (SSH opens in Windows Terminal with Windows' own ssh); VNC on the roadmap as Later.
- 1812C out, an action-centre alert while someone is connected in, and a switch for letting others in. Erlend: "I need
  to remote desktop into this machine from work. If it is going to run Roda, it must allow it. It needs to be a
  setting, I cannot have it ask seperately each time I need it." So: a lasting setting (on stays on; only changing it
  needs administrator rights, once), and Roda must work as the shell inside an incoming remote desktop session. Check
  that in the VM round. Windows Home cannot accept remote desktop; say so in the setting there.
- 1813B one "Machines" menu in the menu bar: virtual machines, WSL and remote computers together; the launcher finds
  connections by name too.
- 1814A the roadmap gets section 3i (1794-1808) exactly as shown on the page, and 1621B's note now points to the app
  bar. Roadmap rows for 1809-1813 still need their wording approved on a later page.
- 1815A (page C:\Temp\Claude\roda-1815) the roadmap gets section 3j (1809-1813) exactly as shown on the page, and a
  Later line for VNC (1811B).

Answers of 6 Dec 2026 (page C:\Temp\Claude\roda-appbar), the app bar's open points; all six as recommended:
- 1816A a program with several windows: one line per program, its windows' titles as small lines under it.
- 1817A a click on a running program brings its last-used window forward; Shift+click or a middle click starts a
  new copy. 1818A every screen's app bar lists all open programs. 1819A 260 px wide.
- 1820A pin by right-click or by dropping a program or shortcut on the app bar; order by right-click Move up/down.
- 1821A an "App bar" tick on Roda Settings' Taskbar page, on by default.

Answers of 6 Dec 2026 on themes (page C:\Temp\Claude\roda-themes, themes thread), with Erlend's notes in his words.
Scope of the thread, his "B": fix what is broken, then follow Windows' light/dark (1652A) and a see-through look.
- 1873C the five old Cairo themes (Fade, Flat, Flat Accent, White, MiniMeow) are deleted. Erlend: "We want to add a
  glass and a metal theme in addition to light and dark. Those will not be Ianitor Light and Dark, but belong to Roda,
  even though we first created them in Ianitor (actually Dossier, but you know)."
- 1874B Ianitor Light is Default's light partner. Erlend: "Roda default is Cairos shape. Ianitor Light is Rodas shape."
- 1875B a "Follow Windows' light/dark setting" tick with two lists (theme when Windows is dark, theme when it is
  light). Erlend asked: "Is windows dark/light even reachable through Roda?"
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
- Build choices (page C:\Temp\Claude\roda-themes-build), all five as recommended:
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
- Slices 4-6 (page C:\Temp\Claude\roda-themes-build-3), all three as recommended: 1893A the roadmap gets section 3o,
  the 1652A note and the two Later lines exactly as shown; 1894A the message to Ianitor (MenuBrandText, the theme
  names, PE Dark saved as "Ianitor", Metal Light is light) goes now, as shown; 1895B the live test of follow-Windows,
  the switch and the blur runs on erbo2 now, with Windows put back to the mode it had.

Answers of 6 Dec 2026 (page C:\Temp\Claude\roda-menubar), the menu bar's new choices; all seven as recommended.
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

Answers of 6 Dec 2026 on the clock (page C:\Temp\Claude\roda-menubar\clock.html), with Erlend's notes in his words. They
add to 1903A. Erlend also said: "You never asked me for MY ideas, just went off on your own. I would like to see if any
other open source projects for clocks exist - I can imaging offering a count-down, a count-up, and there are several
other time standards out there besides the 24/12 clock." So the clock build waits for a survey of open-source clocks
and his own ideas (next page from 1915).
- 1907C a small round face (beside the text or instead of it) and the time in words, both choices in the Clock group.
- 1908A a hover card: full date, week number, day of the year, UTC, time signed in, the world clocks.
- 1909B Roda's own month view (week numbers, Norway's public holidays computed by Roda, arrows, back to today), plus
  .ics calendar files added in Settings, read only, their days marked and named on hover. Erlend: "This is very nice,
  for those of us that have a Rainlendar memory."
- 1910B named world clocks (Windows' time zones) in the clock's menu and the hover card, each with a tick to show it on
  the bar, dimmer.
- 1911B countdown timer and stopwatch in the clock's menu, the running one on the bar (click to pause or stop), and
  named alarms (once or on chosen weekdays); endings are action-centre alerts, no sound (1766).
- 1912A right-click the clock: copy the date and time as local, ISO 8601, long date, Unix time; middle click copies the
  first.
- 1913A a working-day line under the clock (hours and free days set in the Clock group; off by default). Erlend: "very
  good idea".
- 1914A an action-centre alert when Windows' last time sync failed or the clock is more than a minute off; "Set the
  time now" in the clock's menu (administrator rights asked by Windows).
- Erlend's own picks (6 Dec, in chat, after the survey C:\Temp\Claude\roda-menubar\clock-survey.md): "count-down,
  count-up, Swatch beats and a binary clock, hexadecimal and french decimal time", and "Can we add a gregorian calendar
  conversion?" Decided: all of these are built. Count-down to and count-up from named moments or dates; Swatch Internet
  Time (.beats), a binary clock, hexadecimal time and French decimal time as clock faces; a calendar converter between
  the Gregorian calendar and the calendars .NET carries (Julian, Hijri, Hebrew, Persian, Japanese era, Chinese and
  Korean lunisolar, Thai Buddhist), both ways. Still open, for the next page (from 1915): where each shows (bar, hover
  card, clock's menu) and how the converter looks.

Answers of 6 Dec 2026 on clock faces, counts and the converter (page C:\Temp\Claude\roda-menubar\clock2.html); all nine
as recommended. Erlend's ideas first, in his words: faces show "either instead of the clock or in a box beneath the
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

Answers of 6 Dec 2026 on the Machines menu and feature desktops (VM-support thread; page C:\Temp\Claude\roda-machines).
Erlend opened the thread with "new thread Roda VM support" and picked A, "build the first Machines menu", adding: "but I
want to do some roadmapping. Also - I want to explore the idea of feature desktops, of running real or virtual desktops
with only a certain type of app on them in fullscreen, like it becomes a part of the desktop. This would work for a
media-type desktop or the VM-Remote-desktop". Found in the code first: no Hyper-V, WSL, VMConnect or remote desktop code
exists (the network menu only ignores Hyper-V's virtual adapters); Roda redraws its bars on screen changes and has a
manual "force software rendering" setting, but does not notice remote sessions connecting or dropping.
- 1930A a word menu "Machines" on the left after Places, always there; its sections (Virtual machines, WSL, Remote
  computers) show only what the PC has; with nothing in it, it holds "Add a remote computer...". Also: Hyper-V Manager.
- 1931A a plain click connects, starting a machine that is off first; the submenu opens on hover. Erlend: "Keep a
  stop/shut down option handy, not let it run the entire startup." So while a machine is starting, stopping it is right
  there (the line and its submenu), and Roda never makes you wait for the start to finish before you can stop it.
- 1932C Connect opens VMConnect (any VM); "Connect with Remote Desktop" (Remote Desktop Connection through Hyper-V's
  console port, enhanced session only) is added to the submenu once proven on erbo2.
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
- Then Erlend asked for a survey: which VM engines exist, how well Roda can drive each, open or closed, several images;
  and which remote desktop managers are open source and could give Roda code. Survey and cards 1943-1951 on
  C:\Temp\Claude\roda-engines (the survey is on that page). Survey findings: Hyper-V, Windows Sandbox and VMware
  Workstation closed; WSL (MIT since May 2025), VirtualBox (GPL-3; Extension Pack closed, personal/school use only),
  QEMU (GPL-2), Multipass (GPL-3) open; free ESXi (8.0 U3e, April 2025) has write interfaces off; every open-source
  remote desktop manager (mRemoteNG, 1Remote, Remmina, RustDesk) is GPL/AGPL (ideas only); code can come from FreeRDP,
  Guacamole, Myrtille (Apache 2.0), MarcusW.VncClient community fork (MIT) and RemoteViewing (BSD-2) for the VNC Later
  line, SSH.NET and PuTTY (MIT). Answers 6 Dec 2026, with Erlend's notes in his words:
- 1943A Windows Sandbox in step 1: a "Windows Sandbox" line with Start, Connect, Stop, shown only when the feature is
  on (uses `wsb`, Windows 11 24H2 and up).
- 1944D VirtualBox, then VMware, straight after step 1, before Roda's own remote desktop window. Erlend: "Yes, but this
  is for testing and development, right? I don't want to force all the users to download vb and vmware." Answer: Roda
  never downloads, installs or bundles them; their part only shows machines of an engine the user already has, and is
  invisible otherwise. Installing them on erbo2 for testing needs his yes first.
- 1945A QEMU gets a Later line on the roadmap (Erlend first picked B and asked "What are the upsides of using QEMU?";
  after the answer in chat he changed it: "since we support qcow2 images in ianitor, we should have an engine to run
  it, I feel. include qemu in the roadmap"). As with 1944, Roda never installs or bundles QEMU; its part shows only
  when QEMU is on the PC. With QEMU there, .qcow2 disks (1948B) run in it directly, and its qemu-img is the converter.
- 1946A Later line: hypervisors elsewhere in the Machines menu with start, stop and state; Proxmox and another PC's
  Hyper-V first.
- 1947A one "Virtual machines" list with a small engine tag per line (left out with a single engine).
- 1948B "New machine from a disk or disc..." makes a Hyper-V VM from .vhdx/.vhd or one that boots an .iso; other
  formats converted only with a converter already on the PC; Roda brings none.
- 1949A WSL distributions of other programs hidden by a list of known names, "Show hidden ones" at the bottom.
  Erlend: "We need to do a seperate pass on how we will handle docker and pods. Important to get right, and I have
  mixed experiences about all of them." OPEN: a separate pass on Docker, Podman and containers in Roda.
- 1950A Windows' own remote desktop control for Roda's own window, PROVISIONAL. Erlend: "I need to see what Freerdp
  does worse than microsoft, because I am not in love with microsoft. I would prefer having a client we could pick apart
  and improve ourselves, f.e. the blackscreen bug after several connection breaks." Compared in chat 6 Dec (FreeRDP on
  Windows: no Remote Credential Guard yet, no Credential Manager or Windows Hello of its own, its Windows client the
  least kept, Roda would do drawing, keys, clipboard and screens itself, security fixes ours to ship, /vmconnect for
  Hyper-V unproven; for it: open, patchable reconnects, the same client on Linux, Roda can draw over it; the black screen
  is more likely the remote side, a client can only work round it). Then asked A probe first / B FreeRDP now / C keep
  Microsoft's. CONFIRMED 1950A, Erlend: "1950a. We are probably going to spend some time developing freerdp for roda,
  but I am fine using mstsc to start with." So: Windows' own control first; a FreeRDP probe (build from source on D:,
  compare against a Hyper-V VM and his work PC with repeated drops); later probably a FreeRDP client of Roda's own.
- 1951B folders of his own ("Work", "Home lab") for remote computers and VMs alike, each a submenu, made and filled by
  right-click.
- 1952A (6 Dec 2026, page C:\Temp\Claude\roda-machines-roadmap): the roadmap text for 1930-1951 went into
  docs/ROADMAP.md exactly as shown: section 3l between 3k and 3m; 3h cards 1791 and 1792 now "straight after the
  first Machines menu (1944D)" and "after VirtualBox (1944D)"; in section 4 the 494 line ends "Feature desktops on
  virtual desktops come with it (1942A).", the VNC line names MarcusW.VncClient (MIT) and RemoteViewing (BSD), and two
  new lines: QEMU (1945A) and machines on other computers (1946A). Not committed yet.
- FreeRDP probe step 1 done 6 Dec 22:15: FreeRDP 3.34.1 built in D:\Dev\freerdp-probe\install\bin (wfreerdp, which
  FreeRDP now calls deprecated, and sdl-freerdp); one local patch to its SDL3 client; the PC blue-screened (0xEF, also
  on 5 Dec) during an all-core build, so builds run on 3 cores. Details in the plan file. Next: the targets (step 2).
- FreeRDP probe done 6 Dec (stopped by Erlend after step 3, "stop here, put the choices on the page"). Target:
  homeserver3 (192.168.1.99) from erbo2. Results: C:\Temp\Claude\roda-freerdp-probe\results.md. Windows' part all
  fine. Both FreeRDP clients connect, sign in, picture, keys, clipboard, sound ("seems to work"); faults, all in the
  client windows: full screen behind Windows' taskbar, black frames on resize and screen moves (Media Foundation,
  "experimental", is a suspect), poor own screens, a false "identification has changed" alarm on a first connection.
  wfreerdp felt better than the SDL client ("the latter seemed better than the middle one"). Drops made on erbo2
  itself do not count (every client ends the session at once); the reconnect black screen is still untested.
- Answers of 6 Dec 2026 after the probe (page C:\Temp\Claude\roda-freerdp-next), all as recommended:
  2106 Keep as is: Windows' part in the first remote desktop window; Roda's own FreeRDP client a later step (1950A).
  2107A: that client is Roda's own window on FreeRDP's connection core: Roda draws, keeps the last picture while a new
  one is built, its own full screen over the taskbar, its own sign-in and certificate screens; no FreeRDP client ships.
  2108B: the build without Media Foundation is tried when Roda's FreeRDP client is built, with the drop test.
  2109A: the drop test then by pulling erbo2's network cable about 30 seconds per client.
  2110A: D:\Dev\freerdp-probe (4.6 GB), the .pem in AppData\Roaming\freerdp and the probe folder stay until the FreeRDP
  step starts.
  2111A: check both faults (SDL 3.4.22 build guard; the first-connection alarm) against FreeRDP's source and open issues
  and write the reports in a file; Erlend posts them himself if he wants. Done 6 Dec:
  C:\Temp\Claude\roda-freerdp-probe\freerdp-reports.md. The SDL guard is fixed on FreeRDP master (afaa5ee40d, 2 Dec);
  the certificate log messages are swapped in tls.c, still on master; posted at Erlend's request on 6 Dec as
  https://github.com/FreeRDP/FreeRDP/issues/14509 (the dialogs are right, see FreeRDP #11943).
  Not in docs/ROADMAP.md (2106 keeps the plan as it stands).

Answers of 6 Dec 2026 on containers and the Linux desktop in WSL (VM-support thread; page C:\Temp\Claude\roda-containers):
- Facts found: this PC has Docker Desktop 4.97 (its `docker-desktop` WSL distribution stopped), no Podman or Rancher
  Desktop, and WSL 3.0.5 with Windows' own container tool `C:\Program Files\WSL\wslc.exe` (WSL containers, public
  preview June 2026). Docker Desktop since 4.46 updates its components silently by default. Libraries: Docker.DotNet
  (MIT) for Docker and Podman; Microsoft's own C# interface for wslc.
- Erlend's experiences: "I have had several uptime problems with docker desktop. It frequently installs 'updates', and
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
- 2105A (page C:\Temp\Claude\roda-containers-roadmap): the roadmap text went into docs/ROADMAP.md exactly as shown:
  section 3r after 3q; containers before VirtualBox in 3h card 1791 and in 3l's opening line and 1944D row; section
  4's Linux desktop line now covers Linux virtual machines only. Not committed yet.
- Numbers: the page first showed 2000-2004, which the wallpaper and first-run threads had already used (2000-2014),
  and the info-stamp page uses 2015-2025. Renumbered on 6 Dec: 2000-2004 of this page are 2100-2104.

Answers of 6 Dec 2026 on feature desktops (feature desktops thread local_4901ca22; page
C:\Temp\Claude\roda-feature-desktops; code check and open-source survey in the shared session notes,
feature-desktops-survey.md). Erlend's own ideas first, in his words: "I want one desktop that is dedicated to a certain
function or task, that no other windows can be placed on top of. For the media desktop, we want music, video, youtube,
stream sites, spotify etc. Consumption of media. We could also set up a hardware feature page with values from the
hardware tool [Ianitor's Hardware tool, ianitor-hardware.ps1] ... I just want it to fill one screen, either real or
virtual, and deny that screen to anyone else." Also: "The idea might be an embedded webpage" (Roda has no web engine;
WebView2 is on Windows 11, 158.0.4370.61 on erbo2), and "these small usb-attached vanity screens are especially well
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
  Erlend: "i have never used the serial panels. late, late roadmap" - so the serial panels go at the very end of
  section 4 (Later), behind everything else there.
- 1974A the roadmap text for 1960-1973 (page C:\Temp\Claude\roda-feature-desktops-roadmap) went into docs/ROADMAP.md
  exactly as shown: section 3m after 3k (3l, the Machines menu, 1952, goes between them when it lands), a sound-device
  line in section 4 after the VNC line, and the serial USB panels as the last line of section 4.
- New idea after 1974A (6 Dec), Erlend: "Claude or other AI is also a definite feature desktop". So an AI kind joins
  Media, Machine, Hardware and Web page. Asked for his ideas, he answered: "I believe this is one area where you tell
  me - how could we build a feature desktop to best exploit what claude is capable of for a power user?" Then, while
  the page was made: "adding "send to AI" to the screengrabber or a similar mechanism sounds very smart", and "keep
  also in mind that other users might prefer other clients than claude (Shocking, I know), so we have to have a
  template that can also work with other clients". Rules kept on the page: any AI client, through a client profile;
  Roda never holds an AI account, password or API key and sends nothing to any AI by itself (it puts things into the
  AI's window, you press send); nothing invisible (what Roda writes is shown first); developer tools (1804A) and
  Roda.Mcp (1805A) unchanged. Answers of 6 Dec (page C:\Temp\Claude\roda-ai-desktop), all as recommended:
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
  a key of its own for "crop and send". Erlend: "Does the AI know which thread these should belong to?" Answered in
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
- Then Erlend: "I think the mockup for the feature desktop might defined how the template for the other feature
  desktops might look. I think it will work well with the media desktop, for instance", and "note that a small,
  important bit of the feature desktop, is to consolidate resources, so ideally, the feature desktop is cheaper to run,
  resource-wise than all the similar programs together." Answers of 6 Dec (page C:\Temp\Claude\roda-desktop-template),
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
- Roadmap wording for 1975-1991 (page C:\Temp\Claude\roda-feature-desktops-roadmap-2; feature desktops thread, second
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
- Draft public text `docs/ai-client-profiles.md`: needs Erlend's yes (card 2141) before it is committed.
- Tested: unit tests; the command against a stand-in listener from bash, cmd-free PowerShell and with the hook JSON on
  stdin. Not tried in a running Roda (ask before starting one).
- Erlend, 7 Dec 2026, in chat: "I don't want any of the feature desktop icons to take up top bar space at all. They
  can have a secondary top bar, but I want to keep the top bar as unison as possible over all the desktops." So no
  AI session icons and no feature-desktop icons or marks on the menu bar of any screen; this changes where 1977A,
  1989A, 1965A and 1941B's marks show: on a secondary bar instead. Card 2131 (place on the top bar) withdrawn; the
  secondary bar's cards are 2142-2143.
- Answers of 7 Dec 2026 (page C:\Temp\Claude\roda-ai-states), with Erlend's notes in his words:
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
  no stopgap in the action centre). Erlend's words: "A, build the AI desktop now". Then: "we want to build these a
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
- Live test, 7 Dec 2026 (x64, Erlend's go): the AI page, the Connect window, the camera menu and its submenu, the Shift
  list (with a test session from the real `--ai-state` command: "Claude Code: Claude (roda)" first, "matches the
  window you grabbed") and the Keys row (Shift+Print Screen registered, not taken) all drew as meant; pictures in
  C:\Temp\Claude\roda-ai-states\live. Connect, Connect again (nothing written) and Disconnect on a copy of his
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
- Cards 2130-2143 (page C:\Temp\Claude\roda-ai-states): icon look and place, done icons, many sessions, the alert,
  the crop-and-send key, the pictures folder, pasting, the empty case, the settings page, the write-up. The menu-bar
  icons, Connect/Disconnect and "Send to AI" wait for them.

### The AI desktop (7 Dec 2026, third thread; cards 2144-2149)

Erlend, 7 Dec: "A, build the AI desktop now" (before the Machines menu; replaces the order in 1984B), built as its own
feature-desktop base apart from the media thread's (claude/media-desktop-22c3b6, src/Roda.FeatureDesktops), so the two
can be compared ("best-of-breed comparison later"). Only Roda.Ai is shared.
- Answers of 7 Dec 2026 (page C:\Temp\Claude\roda-ai-desktop-2), all as recommended: 2144A a screen becomes the AI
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

Live test, 7 Dec 2026 (x64, Erlend's go, his choice B: the Claude app left out with a temporary user profile, three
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
Code session inside the Claude app still gave the Claude app. Once Erlend had logged the command-line claude in, the
rest was tried in a `wt` tab: a task that ran a tool gave working, working (after the tool), done and ended; an
interactive session asked to write a file with --permission-mode default gave working, then waiting at the permission
question; every one with the Windows Terminal window. (Without --permission-mode default this Claude Code wrote the
file and ran `echo hi` without asking, so no waiting came.)

Second live test, 7 Dec 2026 (x64, Erlend's go, B again: the Claude app left out with the temporary profile; three
real Claude Code sessions, each in its own `wt -w new` window, with the profile's hooks in a settings file of their
own): all three windows were taken onto the AI screen and the bar showed them waiting (the permission question),
working (a 4-minute command) and done, in that order, with the Gemini window that was open; the strip and the grid drew
them. Closing a window took its session off within 3 seconds; Stop gave the title bars back, and Gemini came out of
efficiency mode. Found: an elevated window (an "Administrator: Windows PowerShell" console) stays on the AI screen;
Windows Terminal keeps its own tab row with its buttons, since it draws its own title bar (not fixed); with four
windows the grid's 3 + 1 rows left two corners empty, where the desktop and the elevated console showed.
Fixed the same day (Erlend asked): the grid's short last row now shares the whole width (no empty corner; tiles in a
row keep one height, the last row's are wider; tests). An elevated window cannot be moved, sent back or minimised by
a Roda that is not elevated (tried: SetWindowPos and ShowWindow both give "access denied"), so Roda now says once in
the action centre that it stays, and why when Windows says it runs as administrator (the token's elevation), keeps
the AI windows and the strip above it while it is not the window in use, and forgets it (and takes the alert away)
once it is closed or moved off by hand, so it is tried again if it comes back. Tried live (B again, Erlend's go): the
grid put the three terminals on top and Gemini across the whole bottom row; the action centre showed "\"Administrator:
Windows PowerShell\" stays on the AI screen" with the administrator reason. Found in that test: putting the AI windows
back on top with HWND_TOP does nothing while Roda is not the program in use (Windows answers yes and changes nothing);
"always on top" and straight back does work (Native.RaiseFromBehind), and then, with the console in use, it stayed in
front, and within a second of switching to another screen's window Gemini was above it again, the focus unmoved.
Pictures E-grid-filled.png and F-console-behind.png in C:\Temp\Claude\roda-ai-desktop-2\live2. Settings put back
byte for byte; the test profile deleted; Roda quit. Roda.Search.Tests' HostAnswersOnThePipeAndStops failed in these
runs because a RodaSearchHost not started by this thread (since 11:32) held the search pipe; nothing here touches it
(it passed again once that host had gone).

Windows Terminal's tab row (Erlend's A, 7 Dec 2026): it has no outside switch to hide it (focus mode is only inside
the terminal, in its settings, or a flag for a new window), so on the AI screen Roda clips it away with a window
region: the tab row's bottom is found with UI Automation (the Tab element; 56 px below the visible top on the wide
screen), the window is placed that much higher (Layouts.WithCutAbove, test) so what is left fills its place, the
region is set again after every move, and the strip's picture leaves the tab row out too (the thumbnail's source
rectangle). Release gives the whole window back. Tabs still change with Ctrl+Tab; the AI bar names the sessions.
Built and tested (22 AiDesktop tests). Seen live the same day (B, Erlend's go, three real Claude Code sessions in
`wt -w new` windows): each got a 71 px cut (the tab row and the band above it), the grid and the large place showed
the terminals from their first line with no tab row or buttons, the strip's pictures left the tab row out, and Stop
gave each window its whole shape back (no region left). Pictures G-grid-no-tabrow.png, H-strip-no-tabrow.png and
I-after-stop.png in C:\Temp\Claude\roda-ai-desktop-2\live2. Seen in passing, not changed: the 6 px gaps between
places show whatever lies behind (here the administrator console); Erlend, 7 Dec: "the gap is not important right
now". Settings put back byte for byte; profile deleted; Roda quit.

Not tried in any of the live tests: the menu bar's and desktop's right-click lines (only through the control command),
a click on a strip picture by hand, unplugging the screen, efficiency mode's effect (Roda listed the processes behind
as in it), the Stop hook with a real Claude Code session that was then answered by hand. Pictures of the first test:
C:\Temp\Claude\roda-ai-desktop-2\live; of the later ones: C:\Temp\Claude\roda-ai-desktop-2\live2. In every test
Developer tools were ticked only for the test and settings.json was put back byte for byte (SHA-256 checked). The
Roda from the silly-ptolemy-63412f worktree was quit with /quit for the first test (Erlend's yes) and not started again.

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
  between places show what lies behind (not important now, Erlend 7 Dec).
- Commits on claude/ai-states-1108e5, none pushed: 6653771 the AI desktop base (2144A-2149A); e164af3 and 22d7c1a the
  session finds Windows Terminal's window, also with real Claude Code hooks; 34ae5c6 and c1542c8 handover notes of the
  hook and live tests; 23d5027 the grid fills every row, administrator windows get a note and stay behind; d03d459
  Windows Terminal's tab row clipped away; a2e790c roadmap 3n status (Erlend's approved wording). Two files changed by
  another session are left uncommitted in this worktree: src/Roda.Ai/AiClients/gemini.json and
  src/Roda.Ai.Tests/AiTests.cs.
- Where it stands (7 Dec 2026, end of the third thread): everything Erlend asked is built, tried live and committed.
  Open, nothing started: the comparison with the media desktop's base (claude/media-desktop-22c3b6) and, after it, the
  Feature desktops settings page (2144A); the "Not tried" list above; the gaps. Nothing waits on a card.

## The app bar (built 6 Dec 2026, branch claude/app-bar-8e1505, merged into claude/action-centre-ab5678 the same day; 1798A-1800A, 1816A-1821A)

- In `Roda.ActionCentre`, sharing the action centre's edge code: `EdgeGeometry` (which screens get a strip, where the
  panel goes, the slide, pure and tested), `EdgeStripSet` (the strips of one side; the action centre uses it too now),
  `EdgeStrip` (a side: the left strip draws its thin line on the right), `EdgeTrigger` (unchanged), and
  `EdgePanelStyles.xaml` (the strip button, icon and pin styles, merged into both panels).
- `AppBarHost` (one panel, a strip at the left edge of every screen, opens on the screen the pointer rests on, the
  pin reserves 260 px), `AppBarPanel` (the lines, right-click menus, drop to pin), `AppBarLines` (pinned first, then
  open programs in the order they appeared; windows matched by program file or app id; pure and tested),
  `WindowWatcher` (ManagedShell's window list plus the classic-taskbar sweep, as RodaBar; last-used window; names and
  icons), `IAppBarPrograms` / `IAppBarOptions`.
- In Roda: `AppBarAdapters.cs` (MenuBarExtensions) keeps the pin in `AppBarPinned` and the pins in the Programs list's
  Quick Launch category (the Windows taskbar pins taken over at the first start); `MenuBarExtensionsShellExtension`
  starts and stops it with `EnableAppBar` (the tick, 1821A) and tells it about full-screen programs. RodaPE: none
  (`#if !RODAPE`, the tick hidden).
- Right-click on a program: Start (or Start a new copy), "Run as another user..." (1809C; Windows' own box, cancelling
  is not an error; not for Store apps), Unpin / Move up / Move down or Pin, Close window(s). On a window title: Bring
  forward, Minimise, Close.
- Control channel: `Roda.exe /ctl appbar open|close|pin|unpin|state` (state lists the lines), `picture appbar`, and
  `status` has an `appBar` part. Roda.Mcp has `roda_appbar`. `appbar open` opens on the screen the pointer last
  rested on.
- Found and fixed in the live test: Windows taskbar pins read by a 32-bit program name "Program Files (x86)" for
  64-bit programs (Chrome), so a pin's program file is looked for in the other Program Files folder before windows are
  matched (nothing is saved). A packaged app's window may carry no app id (WhatsApp showed as "WhatsApp.Root"): a
  program in WindowsApps is now named and matched by its process's app id.

Live test (6 Dec 2026, 64-bit, Erlend's four screens): a strip on all four left edges, including the main screen's
where it meets the left screen (1799A); a 80 ms brush and a normal-speed pass into the left screen do not open it;
resting opens it, it stays over the panel, closes on leave; it opens on the left, small (125 %, 325 px) and upper
screens; pinned, a maximised window ends at the bar (left edge 252 = 260 less the 8 px border) and grows back
unpinned; a title-bar pin under the bar hides while it is open. Not tried live: clicking lines, the right-click menus,
dropping a file to pin, "Run as another user...".

Numbers: 1800-1815 went past the 1780-1799 reservation below; check the Ianitor handover for a clash. 1816-1821 are
the app-bar session's page (C:\Temp\Claude\roda-appbar, branch claude/app-bar-8e1505). 1822-1827 are the
virtual-desktop icon page (C:\Temp\Claude\roda-desktops). 1828-1835 skipped (Ianitor used 1835A). 1836-1843 the
RodaPE-in-a-VM page (C:\Temp\Claude\rodape-vm-drive). 1844-1849 programs per desktop and names
(C:\Temp\Claude\roda-desktop-apps). 1850-1864 wallpaper and signing in (C:\Temp\Claude\roda-wallpaper-logon); 1865 their roadmap
wording (C:\Temp\Claude\roda-3k). 1866-1872 the rename (C:\Temp\Claude\roda-rename). Ranges agreed between threads on 6 Dec: 1873-1899 Roda themes
(1873-1895 used, C:\Temp\Claude\roda-themes, roda-themes-build and roda-themes-build-3; next free in it 1896),
1900-1929 menu bar options (1900-1906 used, C:\Temp\Claude\roda-menubar; 1907-1914 the clock ideas, clock.html, and
1915-1923 clock faces, counts and converter, clock2.html, same folder, all answered; next free in it 1924), 1930-1959 Roda VM support (1930-1942 used, C:\Temp\Claude\roda-machines; 1943-1951 engines and remote desktop,
C:\Temp\Claude\roda-engines; 1952A the roadmap text for 1930-1951, C:\Temp\Claude\roda-machines-roadmap, in docs/ROADMAP.md; next free
in it 1953), 1960-1979 Roda feature desktops (thread local_4901ca22, started 6 Dec; 1960-1973 used and answered, C:\Temp\Claude\roda-feature-desktops; 1974 their roadmap text,
C:\Temp\Claude\roda-feature-desktops-roadmap; next free in it 1975), and 1980-1999 also to the feature desktops thread
(claimed 6 Dec; 1975-1985 the AI desktop page, C:\Temp\Claude\roda-ai-desktop, answered; 1986A in chat; 1987-1991 one template for
every feature desktop, C:\Temp\Claude\roda-desktop-template, answered; 1992-1994 the roadmap text for 1975-1991,
C:\Temp\Claude\roda-feature-desktops-roadmap-2, answered; next free 1995). Next free in the menu bar range: 1924.
Used by other threads without a claim here (found 6 Dec): 1995-2002 wheel wallpapers (C:\Temp\Claude\roda-wallpaper),
2003-2014 the first run (roadmap section 3q), 2015-2025 the info stamp (C:\Temp\Claude\roda-info-stamp).
2100-2129 Roda VM support (claimed 6 Dec, when 1930-1959 filled up; its first claim of 2000-2019 clashed and is
withdrawn): 1953-1959 and 2100-2104 containers, front and back ends, the Linux desktop in WSL
(C:\Temp\Claude\roda-containers); 2105A their roadmap text, C:\Temp\Claude\roda-containers-roadmap, in docs/ROADMAP.md; 2106-2111 after the FreeRDP probe (C:\Temp\Claude\roda-freerdp-next, answered); next free 2112.
2130-2149 the AI states and "Send to AI" build (claimed 7 Dec 2026, branch claude/ai-states-1108e5; page
C:\Temp\Claude\roda-ai-states). Threads: write your claim here before you use a number.

## Rules for the build (from Erlend's standing instructions)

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
on auto-hide until the watchdog or the next start puts them back (1807A). End it cleanly:

```powershell
& "<path>\Roda.exe" /quit        # 0 ended, 2 not running, 3 did not end within 20 s
```

The control channel needs "Developer tools" ticked (Roda Settings, Advanced) and a restart of Roda. Then:

```powershell
& "<path>\Roda.exe" /ctl status                  # pid, build, ready, screens, action centre state
& "<path>\Roda.exe" /ctl panel open              # open | close | pin | unpin | state
& "<path>\Roda.exe" /ctl alert post title=Hi message=Test colour=red
& "<path>\Roda.exe" /ctl appbar open             # the app bar: open | close | pin | unpin | state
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
