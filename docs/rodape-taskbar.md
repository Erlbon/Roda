# RodaPE window bar (RodaBar)

RodaPE addition (not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.

RodaBar replaces Cairo's dock (the centred, Mac-style launcher bar) with a Windows-style window bar, built for a
rescue PE with few windows. Decided 1 Dec 2026 (decision page questions 110-120).

## What it does
- Takes the whole bottom line of the screen, 44 px high (reserved as an app bar, like the dock was).
- One entry per open window: the program's icon, the window title, and under it the program's file name
  (`cmd.exe`, `regedit.exe`). Equal widths up to 220 px; with many windows the entries shrink together, the
  close X goes first (below 110 px), then the text (below 56 px, icon only). Full title in the tooltip.
- States: **active** (lighter box, amber top line, bold title); **normal**; **minimised** (dimmed icon, grey italic
  title); **not responding** (dark red box, "(not responding)" after the title, Windows' own IsHungAppWindow test);
  **asking for attention** (amber outline that blinks three times and stays until the window is brought forward;
  from ManagedShell's shell hook, HSHELL_FLASH); **just opened** (an amber glow for 3 s, so a window that opened
  behind another is still seen; nothing is pulled to the front by itself).
- Click an entry: brings the window forward (its open dialog, if any); click the active entry: minimises it.
- X on each entry: asks the window to close (WM_SYSCOMMAND SC_CLOSE, as its own X would).
- Right-click an entry: Bring to front, Minimise, Maximise, Restore, Close, each with an icon.
- Left end: the window count "(3)" with the windows icon; it opens the window list.
- Right end: **Switch** (every window as a big tile in the middle of the screen: icon, title, file name, state, X;
  click a tile to switch; closes on Close, Esc or a click outside), **Window list** (every window with icon, full
  title, file name, state and an X) and **Show desktop** (minimises every window; clicked again, brings back the
  same ones). Alt+Tab is left to Windows: taking it over needs a keyboard hook in the shell, kept for a later,
  full-scale RodaPE (Erlend, 1 Dec 2026).
- Never takes the focus (WS_EX_NOACTIVATE), so the window in front stays the user's.

## Never missing a window
ManagedShell's list is used, plus an own sweep (EnumWindows, twice a second) with Windows' classic taskbar rule:
visible, has a title, not a child, not a tool window, not owned unless WS_EX_APPWINDOW, not cloaked, not the shell's
own process. Any window the sweep adds that ManagedShell did not list is named once in Cairo's log:
`RodaBar: added a window that ManagedShell did not list: "<title>" (<file>)`.

## Files
- `CairoDesktop.Taskbar\RodaBar.xaml`, `RodaBar.xaml.cs` - the bar (new)
- `CairoDesktop.Taskbar\RodaBarEntry.cs` - one entry and its state (new)
- `CairoDesktop.Taskbar\RodaBarNative.cs` - the Win32 calls (new)
- `CairoDesktop.Taskbar\Services\TaskbarWindowService.cs` - opens RodaBar instead of Taskbar (changed, marked
  "RodaPE change"). Cairo's `Taskbar` class stays in the tree; to go back, swap the two lines in `OpenWindow`.

Colours are the Ianitor palette, kept as named brushes in RodaBar.xaml's resources (`RodaBarBack`, `RodaBarAmber`,
...), so a theme can replace them. Icons are drawn as XAML geometries (work offline). Cairo's taskbar settings
(edge, labels, icon size, grouping, auto-hide) do not apply to RodaBar.

RodaBar's own settings (Settings > Taskbar, 3 Dec 2026, 841A and 842B), applied at once:
- **Show button names on RodaBar** (`ShowRodaBarButtonNames`, default on). Off: Show desktop, Window list, Switch and
  On top are icons only; the tooltips keep the names and the window count stays.
- **Under each window title on RodaBar** (`RodaBarProgramText`): 0 nothing, 1 the program's file name (default), 2 its
  full path. The tooltip and the Window list always show the full path.

## Test harness (scratch, not shipped)
A scratch harness, kept outside the repo, hosts the bar's real content in a test window:
`RodaBarHarness.exe render <dir>` (PNGs with made-up entries in every state) and
`RodaBarHarness.exe selftest <dir>` (real test windows and real mouse clicks; writes selftest.txt).
