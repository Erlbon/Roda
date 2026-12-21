# Windows 11 components and services: need versus fluff

Written 21 Dec 2026 from a chat review. Source: general knowledge (cutoff June 2026). **Nothing here was checked against a
running machine**; Microsoft may have changed defaults since. The machine the question came from runs Windows 11
Enterprise 10.0.26200, which has more Group Policy control than Home or Pro. A read-only audit of a real machine
(installed Appx packages, services, startup items, policy state) is still to do.

Overall view: the core OS is solid. The decline in user-friendliness is in the shell and the app layer, and most of
it can be fixed with a handful of tools (Open-Shell or ExplorerPatcher, Files, PowerToys, Windhawk, Group Policy).

## Components a desktop user needs

| Need | Windows component | Open source option |
|---|---|---|
| Kernel, NTFS, drivers, audio, Bluetooth, print spooler, power | Core OS | None realistic. Linux is the only full replacement. |
| Antivirus | Defender | Nothing open source matches its real-time protection. ClamAV is mostly on-demand. |
| Firewall | Windows Firewall | Keep it. simplewall (GPL) is a nicer front end for the same filtering engine. |
| Disk encryption | BitLocker | VeraCrypt |
| Shell tools | Windows Terminal (MIT), winget (MIT), OpenSSH, Task Scheduler, Event Viewer | Already open source or fine. Scoop is an alternative package manager. |
| Virtualisation | Hyper-V, WSL2, Sandbox | QEMU, VirtualBox for VMs. WSL2 itself is open source. |
| Remote access | RDP, Quick Assist | RustDesk, TightVNC |
| Task Manager | Task Manager | System Informer (MIT), successor of Process Hacker |
| Archives | Built-in zip, 7z, rar | 7-Zip |

## Needed, but badly done

These are the main source of the "less user-friendly" feeling.

| Component | Problem | Alternative |
|---|---|---|
| File Explorer | Slow. The context menu hides common actions behind "Show more options". | Files (MIT), Explorer++ |
| Start menu | Recommendations, web results and ads. | Open-Shell, or Windhawk mods |
| Taskbar | Fewer options than Windows 10 (no side docking, limited grouping). | ExplorerPatcher (GPL), Windhawk. StartAllBack is closed and paid. |
| Search | Weak indexing, with Bing mixed in. | PowerToys Run / Command Palette (MIT), Flow Launcher. Everything is excellent but closed source. |
| Settings versus Control Panel | The migration was never finished, so settings are split across both. | Winaero Tweaker (not open source) |
| Notepad, Paint, Snipping Tool | Now carry AI features, accounts and nags. | Notepad++, ShareX (GPL), Greenshot, ImageGlass |
| Windows Update | Needed, but forces reboots and bundles unrelated features. | Control it by policy. No open source substitute. |
| OneDrive | Silently takes over Documents, Desktop and Pictures. | Syncthing, Nextcloud client, restic or Kopia for backup |
| Window management | Snap layouts are decent but limited. | PowerToys FancyZones, GlazeWM |

## Mostly fluff or hostile to the user

| Component | Why |
|---|---|
| Copilot (app, key, Notepad and Paint integrations) | Wanted by few desktop users. |
| Recall | Screenshots the user's activity. Large privacy risk, little everyday value. |
| Click to Do, Cocreator, Image Creator | AI features attached to apps that did not need them. |
| Widgets, News and interests | A content feed that keeps a WebView process running. |
| Spotlight wallpaper, Start and lock-screen tips, suggested apps, Store-promoted apps | Ads in the operating system. |
| Consumer Teams/Chat, Clipchamp, Solitaire, Xbox Game Bar | Only useful if used. Game Bar matters to gamers. |
| Web search in Start, Edge nags, Advertising ID | Serve Microsoft's revenue, not the user. |
| Mandatory Microsoft account at setup | Pure friction. |
| Telemetry (DiagTrack, Connected User Experiences) | On Enterprise, set to the minimum by policy. |

Mixed cases: Phone Link is useful for Android users. Delivery Optimization (peer-to-peer update sharing) saves
bandwidth only on a LAN and is best off at home.

## Removing the fluff

- **Group Policy on Enterprise is the safe route.** It covers telemetry, Copilot, Widgets, Spotlight, consumer
  features and web search in Start. Recent builds may also have a policy to remove default Store apps; not verified
  on 26200.
- **Open source debloat tools** (privacy.sexy, Win11Debloat, Chris Titus' WinUtil, Tiny11 builder) work but are
  risky. Updates can undo them, and a script that deletes components can break servicing. Read any script before
  running it and prefer policies.
- **Replacing the whole OS** with Linux (KDE Plasma is the closest to Windows) is the only way to remove all of it.
  It costs Windows-only software and games with anti-cheat.

## The same list against LiberNT as the base OS

Sources: LiberNT's GitHub tree on 21 Dec 2026 (master, last push 07:08 UTC), read by folder and source size only.
The tree was read, not run, except that the print spooler and update rows also use the process list of one boot of
the 9 Dec image (21 Dec 2026). "Stub" means a service with 2 to 5 KB of source: a reading of file size, not
verified. The runtime facts come from our own runs on 9 and 10 Dec 2026 (amd64 live CD and disk image): x64
PowerShell 7 and the Ianitor quick tests passed once the full ICU package was installed. A WPF test app (.NET 10,
win-x64) passed 12 of 12 checks on the amd64 image on 21 Dec 2026, with software rendering only (render tier 0).
WPF had failed on the i386 image on 9 Dec, before the ICU fix. Roda itself is not covered here. LiberNT says its own
builds are pre-releases for a VM or spare hardware.

### Needed components

| Need | On LiberNT | Fill the gap with |
|---|---|---|
| Kernel, NTFS, USB (xHCI), NVMe/AHCI, UEFI, Bluetooth, Wi-Fi | Present in the tree (`ntfs_new`, `usbxhci`, `drivers/bluetooth`, `wlansvc` 170 KB, `vmbus`). All young. | Nothing needed. |
| Firewall | Partial. `mpssvc` is 36 KB, `bfe` is a 4 KB stub. | Check what the filtering engine does before relying on simplewall. |
| Antivirus | Absent (no Defender or SmartScreen path). | Vigil (own Spoke, watchman role). ClamAV is on-demand only. No OSS real-time scanner of Defender's quality exists on any OS. |
| Disk encryption | Absent (no BitLocker or `fvevol` path). | VeraCrypt needs a kernel driver; whether LiberNT loads it is untested. |
| Windows Update | Stub (`wuauserv` 4 KB, `wusa` 4 KB). LiberNT has its own `lntupdate.exe` ("LiberNT Update", an update agent in `base/setup/libernt`), which runs at boot in the guest; what it updates was not checked. | Scoop or Chocolatey over PowerShell, or Roda's Spokes page. |
| Print spooler | Present, unverified. `spoolsv.exe` runs in the guest (process list of a 21 Dec run on the 9 Dec image). Source is in `subsystems/win/win32k/printing/base/spoolsv` (20 files, about 68 KB). Whether it prints a page was not tested. | Test with a real or virtual printer before judging it a gap. |
| Search | Absent (no `wsearch` path). | Indago (own Spoke). |
| Remote access | Present: `rdpserver` 272 KB, `mstsc` 513 KB. | RustDesk as an add-on. |
| Task scheduler, event log, time, audio | Present: `schedsvc` 98 KB, `eventlog` 104 KB, `w32time` 33 KB. WMI is thin (5 KB). | Nothing needed. |
| Virtualisation host (Hyper-V, WSL2, Sandbox) | Guest side only (`vmbus`); no host side found. WHPX is a Windows feature, so QEMU would need a native build. | Untested. |
| winget, Store, MSIX | Absent. A few `appx*` DLLs exist. | Scoop, Chocolatey or our own part system. |
| Shell tools | Present: `taskmgr` 563 KB, `terminal` 269 KB, `regedit`, `cmd`, `diskpart`, `chkdsk`. | Third-party tools from the first list should run if Win32 compatibility holds. |

### Needed but badly done

LiberNT has the same slots with its own versions: `explorer` (1.9 MB of source, the classic ReactOS shell, not
the Windows 11 look), a `systemsettings` app (1 MB), `dwm` (671 KB), Notepad and Paint. Roda is the planned shell on top, with Spokes for the app layer (Vigil, Indago,
Sincere; Argus and Awam are task manager candidates, on the backburner).

### Fluff and hostile

None found. The tree has no path for Copilot or OneDrive. Widgets, tips, ads, Recall and Microsoft-account setup were
not searched for, and no component's code was read for nags.

### Net result

- **Covered or better:** hardware and drivers, remote desktop, scheduling, logging, shell basics; no fluff found.
- **No substitute on LiberNT today:** real-time antivirus, disk encryption, system search, a virtualisation host, a
  winget equivalent. Windows Update is a stub, but LiberNT has its own updater (not checked). The print spooler
  exists and runs; whether it prints is untested.
- **Gaps our own Spokes can fill:** watchman (Vigil), search (Indago), hardware readings (Sincere).
- **Risks:** Win32 compatibility is uneven and the system is young. Our 9 and 10 Dec runs showed no Storage cmdlets
  (`Get-Disk` and the like), no `reg load`, DISM without `/Image`, and a `chkdsk` that exits 0 and says "Problems
  were found" on damaged volumes, which Ianitor's verdict did not recognise.
