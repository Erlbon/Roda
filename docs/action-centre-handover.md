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

Project `Cairo Desktop/Roda.ActionCentre` (WPF library) with tests in `Cairo Desktop/Roda.ActionCentre.Tests` (51 tests).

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
dotnet build "Cairo Desktop\Cairo Desktop\Cairo Desktop.csproj" -c Debug
dotnet test "Cairo Desktop\Roda.ActionCentre.Tests\Roda.ActionCentre.Tests.csproj"
dotnet test "Cairo Desktop\Roda.Network.Tests\Roda.Network.Tests.csproj"
dotnet test "Cairo Desktop\Roda.Settings.Tests\Roda.Settings.Tests.csproj"
```

At the last commit all four ran clean. The RodaPE configuration (the `RODAPE` define) was not built; the new code is
behind `#if !RODAPE`, so it should not touch it, but check.
