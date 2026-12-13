# Roda as a full Windows 11 shell: gap analysis

Written 9 Dec 2026 (main at 188de93, after PR #26). Rows marked "13 Dec" were tried with Roda as the logon shell in
a Windows 11 VM (main at bb00219f); the others still come from the code and `ROADMAP.md`, where card numbers point.
Not tried on 13 Dec: safely remove hardware, AutoPlay, gestures, a second screen or a resolution change, PowerToys,
dead tray icons, sign-out and restart, Shift at sign-in.

**Summary.** Of 109 shell jobs, Roda has 40, has 15 in part, misses 50, and 4 are still untried. The largest risks
seen on 13 Dec: Win shortcuts opening the Programs menu, no fallback to Explorer from a crash loop, the Settings
app, and other programs' toasts.

Status words:
- **Has**: built in Roda (or in Cairo/ManagedShell code Roda carries).
- **Part**: built, with a named part missing.
- **Missing**: not built; the card says whether it is decided.
- **Untested**: Windows' own feature, which may or may not work with Roda as the shell.
- **Explorer-hosted**: a Windows feature that lives in explorer.exe or a host it starts. Roda must replace it, start
  its host, or go without. Marked with ⚠.

## 1. Start-up, session and recovery

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Be the logon shell (Winlogon `Shell`), switch back | Has | `ShellSwitch.cs` | - |
| Run the Run/RunOnce keys and Startup folders | Part | ManagedShell `StartupRunner`. 13 Dec: Edge's Run entry ran; Windows Security's tray program (machine Run key) was not running after sign-in | - |
| Signal "shell ready" to Windows | Has | `ShellHelper.SetShellReadyEvent` | - |
| Restart after a crash, fall back to Explorer | Part | `Watchdog.cs`; Shift at sign-in starts Explorer (not retried). 13 Dec: two kills 12 s apart did not start Explorer and the watchdog logged nothing; Windows' own restart (`AutoRestartShell`) seems to get there first | 482 |
| Replace a bar that hangs (not crashed) | Missing | Decided | 934 |
| Broadcast `TaskbarCreated` so tray icons come back | Has | ManagedShell notification area | - |
| Lock, sign out, sleep, hibernate, restart, shut down | Has | System menu, ManagedShell `PowerHelper`/`ShellHelper` | 483 |
| Switch user | Missing | Decided | 885 |
| Alt+F4 on the desktop opens Shut down | Missing | Decided | 901 |
| Ctrl+Alt+Del screen, UAC prompts | Has | Windows' own (Winlogon, consent.exe); not the shell's job | - |
| Start-up speed | Part | Ready in 9.6 s (PR #29, open); not measured on a real desktop | 498 |

## 2. Start menu and launching

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| All programs, desktop and Store apps | Has | Programs menu, AppGrabber, freedesktop categories | 485, 2370C-2389A |
| Hide, uninstall, reorder | Has | Edit mode (PR #26) | 2383A-2389A |
| Pinned programs | Has | App bar pins | 3i |
| Most used / recent programs first | Missing | Decided | 878 |
| Word-start and loose matching | Missing | Decided (port PowerToys Run's matcher) | 879, 880 |
| MSI-advertised and shell-item shortcuts | Missing | Decided; such programs can be absent today | 883 |
| App Paths and PATH programs | Missing | Later | 882 |
| Explorer's right-click menu on entries | Missing | Later | 884 |
| Win key opens the menu | Part | `MenuBarHotKeyService.cs`. 13 Dec: opens when Win goes down, so a Win shortcut nothing else handles opens the Programs menu and types its letter there; the menu is also in Win+Shift+S captures | - |
| Win+R Run dialog | Has | `ShowRunDialogCommand.cs` (Windows' own dialog) | - |
| Win+X power-user menu | Missing ⚠ | Explorer-hosted; not decided. 13 Dec: opens the Programs menu | - |
| Jump lists (recent files, tasks) | Missing | Later | 930 |
| Recommended programs to install | Missing | Later (Pinget) | - |

## 3. Search

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Find files | Has | RodaFind, RodaSearchHost, menu-bar box, Win+S | 4c |
| Find programs by typing | Has | Programs menu | 485 |
| Find Settings pages by name | Missing | Decided, after the VM round | 881 |
| Sums, commands, open windows by typing | Missing | Decided | 911, 912, 913 |
| Web results | Missing | Not wanted so far | - |

## 4. Taskbar

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| One button per window, state, close | Has | RodaBar, plus own EnumWindows sweep | - |
| Not-responding and attention states | Has | `IsHungAppWindow`, HSHELL_FLASH | - |
| Bar on every screen, windows per screen | Has | ManagedShell 0.0.374 | 491, 907 |
| Reserve screen space (app bar) | Has | ManagedShell app bar | - |
| Show desktop | Has | RodaBar, Win+D | 499 |
| Window switcher | Has | RodaBar Switch, Window list | - |
| Auto-hide | Missing | Decided; also "hide only when needed" | 867, 933 |
| Group by program | Part | App bar groups by program; RodaBar does not | 3i |
| Middle-click new copy, Ctrl+Shift as admin | Missing | Decided | 868 |
| Drag a file over a button | Missing | Decided | 869 |
| Progress strip and overlay badge (`ITaskbarList3`) | Missing | Decided, "soon" | 870 |
| End task, Move, Size on a button | Missing | Decided | 871 |
| Thumbnail previews and peek | Missing | Later (Cairo's code can come back) | 931 |
| Thumbnail toolbar buttons (play/pause in preview) | Missing | Not decided; needs 931 | - |
| Minimise animation into the button | Missing | Decided | 872 |
| Win+1..9 | Missing | Decided | 903 |
| Mouse wheel on buttons | Missing | Later | 875 |
| Re-initialise after Explorer restarts | Missing | Decided | 877 |

## 5. Notification area and system items

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Host other programs' tray icons | Has | ManagedShell; `SystemTray.xaml.cs`. 13 Dec: the Windows Security icon showed only after Roda had been restarted | - |
| Overflow and hidden icons | Has | `SystemTray.xaml` | - |
| Own icon order, dead icons removed | Missing | Decided | 874 |
| Clock, calendar, world clocks | Has | `Roda.Clock`, clock menu | 1909B-1922A |
| Task list by the calendar | Missing | Decided 9 Dec | 3w |
| Clock menu tidy-up | Missing | Decided 8 Dec (PR #30), not built | 2420B-2426B |
| Network | Has | Network item, repair, internet check | 486 |
| Tailscale and headscale | Missing | Decided 9 Dec; not part of Windows' shell, but in Roda's network item | 3w |
| Volume, mute, wheel | Has | `VolumePanelItem.cs` | 1761 |
| Per-program volume, output device | Missing | Decided | 887 |
| Volume events instead of polling | Missing | Decided | 888 |
| Battery | Has | `BatteryItem.cs` | 1761 |
| Wireless device batteries | Missing | Decided | 935 |
| Bluetooth | Missing | Decided: on/off and paired devices; slot exists, no control (`BarObjects.cs`) | 2362A |
| Brightness | Missing | Decided: a slider per screen, DDC/CI for external ones; slot exists, no control | 2362A |
| Keyboard layout | Part | Wrong in Teams, WebView2, new Notepad | 897 |
| Mic, camera, location in use | Missing | Decided | 935, 1926B |
| Safely remove hardware | Untested ⚠ | Comes as a tray icon; on the VM list | 902 |
| AutoPlay on a new drive | Untested ⚠ | Shell Hardware Detection service starts it; Explorer shows it | - |

## 6. Quick Settings and flyouts

Windows 11's Quick Settings, notification centre and flyouts run in ShellExperienceHost, which Explorer starts.

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Wi-Fi on/off | Has | Network item | 486 |
| Airplane mode | Missing | Not decided | - |
| Bluetooth on/off | Missing | Decided | 2362A |
| Battery saver, power mode | Missing | Not decided | - |
| Night light | Missing | Only a Settings link | - |
| Mobile hotspot | Missing | Not decided | - |
| Accessibility toggles | Missing | Not decided | - |
| Cast (Win+K), project (Win+P) | Has | Windows' own panels open (13 Dec) | 902 |
| Media controls (now playing) | Part | `MediaSessions.cs` on the media desktop only | 3m |
| Volume and brightness pop-up on the keys | Untested ⚠ | Explorer draws it. 13 Dec: volume up showed nothing, but Roda's volume button was greyed, so not conclusive | 902 |
| Windows' own Quick Settings panel | Has | Opens with Win+A and `ms-availablenetworks:` (13 Dec) | 890 |

## 7. Notifications

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Roda's own alerts, history, urgent toast | Has | Action centre, `AlertCenter.cs`, `ToastWindow.cs` | 3f, 1774 |
| Do not disturb, full-screen quiet | Part | `DndPolicy.cs`; switch on the clock not built | 894 |
| Other programs' toasts on screen | Missing ⚠ | Explorer-hosted. 13 Dec: a test toast opened no window and did not reach Roda's alerts | 487 |
| Other programs' notification history | Missing ⚠ | As above | 487 |
| Permission to read notifications | Has | Windows answers "Allowed" with Roda as the shell (13 Dec) | 902 |

## 8. Desktop

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Desktop icons, keys, drag and drop | Has | `Roda.DynamicDesktop` | 493 |
| Right-click menus, New menu, file operations | Has | ManagedShell `ShellItemContextMenu`, `ShellNewMenu`, `FileOperationWorker` | - |
| Wallpaper, per screen, slideshow | Has | Wheel wallpapers, info stamp | 3p, 3s |
| Recycle Bin | Part | In the menu bar; no desktop icon | 900 |
| "File in use" with End task | Missing | Decided | 918 |
| Show desktop per screen | Missing | Later | 876 |

## 9. Windows and desktops

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Alt+Tab | Part ⚠ | 13 Dec: switches windows, but draws no switcher | 902 |
| Task View (Win+Tab) | Missing ⚠ | 13 Dec: Win+Tab opens the Programs menu. Roda's own command (`TaskViewCommand.cs`) not tried | 484 |
| Snap layouts, Win+arrows | Missing ⚠ | 13 Dec: Win+Left and Win+Z open the Programs menu; nothing snaps | 902 |
| Virtual desktops | Part ⚠ | `Roda.VirtualDesktops`; registry fallback. 13 Dec: Win+Ctrl+D opens the Programs menu and makes no desktop; Roda's own switching not tried | 494 |
| Feature desktops, Machines menu | Has | Roda's own | 3l-3n |

## 10. Keys, input and accessibility

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Win, Win+D, E, R, S, I, Pause | Has | `ShellHotKeyService.cs`. 13 Dec: D, E and R work, I opens Control Panel, S opens the Programs menu; Pause not tried | 499 |
| Which Win shortcuts Windows still handles | Has | Known (13 Dec): Windows answers A, K and P; Roda answers V, D, E, R, I, S and Shift+S; nothing answers X, Tab, Left, Z, N, period or Ctrl+D | 488 |
| Clipboard history (Win+V) | Has | Roda's own history opens (13 Dec) | 902 |
| Emoji panel (Win+.) | Missing ⚠ | 13 Dec: opens the Programs menu | - |
| Screen grab (Win+Shift+S) | Has | Roda's screen grabber | 3d |
| Touch keyboard | Missing ⚠ | Explorer's tray button starts it; nothing in Roda. 13 Dec: starting TabTip opened no window the test could see | - |
| Touch and touchpad gestures | Untested ⚠ | Three- and four-finger gestures are Explorer's | - |
| Screen reader names on Roda's own controls | Part | A few `AutomationProperties` only | - |
| Narrator, Magnifier keys | Has | Windows' own | - |

## 11. Look and settings

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Light and dark mode | Has | `WindowsMode.cs`, theme service | - |
| Roda's own themes | Has | | 3o |
| Windows' accent colour | Part | Read, not used as the highlight | 1882B |
| Screen added, removed, DPI changed | Part | Handled; the .NET 10 fix untested with a screen change | 908 |
| Settings app (ms-settings) | Missing ⚠ | 13 Dec: `ms-settings:` and `ms-actioncenter:` links fail with error 0x80040900; classic Control Panel works | 484 |
| Windows Update, Display links | Has | Windows tools strip | 1778 |
| Roda's own updates | Part | Update page in `claude/update-buttons`, not merged | 490, 500 |

## The Explorer-hosted list

These 17 jobs decide how much of Windows 11 still works with Roda as the shell. For each, the VM round answers one
question: does it work, does it work after Roda starts its host, or must Roda build it?

Win+X menu, safely remove hardware, AutoPlay, Cast and Project, the volume/brightness pop-up, Windows' Quick
Settings and its panels (890), other programs' toasts, their history, Alt+Tab, Task View, Snap, virtual desktops,
Win+V, Win+., the touch keyboard, touch gestures, and the Settings app.

## Order to close the gaps

1. **The VM round** (`vm-shell-test.md`, scripts in `dev/vm-shell-test`). Roda as the logon shell, with cards 890,
   902 and 915 plus Win+. and touch keyboard added. It turns every ⚠ row into Has, Part or Missing.
2. **Whatever the VM round finds broken** among Settings, notifications (487), Snap and virtual desktops: these are
   daily needs.
3. **Small taskbar ports from RetroBar (Apache):** 877, 868, 869, 871, 903, then auto-hide 867.
4. **Daily-use gaps:** 870 progress and badge, 878 and 879 for the Programs menu, 885 Switch user, 901 Alt+F4,
   900 desktop Recycle Bin, 897 keyboard layout.
5. **Quick Settings:** Bluetooth and brightness are decided (2362A) and wait for a build; airplane mode, battery
   saver, night light and mobile hotspot have no card yet and need Erlend's decision first.
