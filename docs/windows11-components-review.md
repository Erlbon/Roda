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
