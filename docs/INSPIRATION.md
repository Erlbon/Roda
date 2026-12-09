# Projects to look at for inspiration

Projects Erlend has flagged to look at, and possibly be inspired by. Nothing here is decided.
Licence rule (ROADMAP.md section 5): MIT, BSD and Apache code may be ported with its notice;
GPL, LGPL and AGPL code is ideas only, or runs as a separate engine (its own .exe and repo).

## Mail and calendar: Flectar Mail (added 9 Dec 2026)

- Link: https://github.com/flectar/mail
- What: a native desktop and mobile mail client that also holds calendars, contacts and files,
  stored locally so it works offline. README says it is not yet stable.
- Stack: Rust, Slint UI, HTML mail drawn by Blitz (a Rust HTML/CSS renderer, not a WebView).
- Licence: AGPL-3.0, so ideas only for Roda itself. Could only ever be a separate engine.
- Platforms: Windows x64/arm64, Linux, macOS 14+, Android, iOS.
- Size: about 3.6k stars, about 2,950 commits (checked 9 Dec 2026).
- Ideas worth taking:
  - mail, calendar, contacts and files open as tabs in one window;
  - profiles (Work / Personal) that group accounts, with a colour per account;
  - calendar and contacts over CalDAV / CardDAV, files over WebDAV / JMAP;
  - offline-first store with storage view, snapshots and account backups;
  - importers for Thunderbird, mbox, .eml, maildir, Apple Mail;
  - remote images blocked until allowed; OpenPGP through GnuPG.
- Fits: Spoke-Negotium (work), or the shell's own calendar flyout.

## Coding desktop: EnvKit (added 9 Dec 2026)

- Link: https://envkit.net/ (releases on GitHub: Env-Kit/envkit-releases)
- What: a free local development stack for Windows, macOS and Linux. Runs nginx or Apache,
  several PHP versions, databases, Redis, Mailpit, Node and Python, and gives each project
  a trusted https://name.test address.
- Stack: not found on the site. Licence: not found (the releases repo was not opened).
  Treat as ideas only until a licence is found.
- Ideas worth taking:
  - tray app with a dashboard of services (start, stop, port-conflict check);
  - one-click local hostnames with a locally trusted certificate, no hand-editing of hosts;
  - per-project version pinning (PHP, Node via .nvmrc);
  - mail catcher, log viewer, built-in Git panel;
  - one config file that renders hosts, vhosts and settings;
  - imports existing Laragon / XAMPP / WampServer projects;
  - a local MCP server so AI agents can start services and read logs (compare 1982C).
- Fits: Spoke-Struo (Code desktop).

## Other systems' apps on Windows (added 9 Dec 2026)

Erlend remembered "projects for running Mac apps on Windows and Android apps on Windows".
These are the likely ones (found by web search 9 Dec 2026; repos and licences not yet checked):

- WSM, Windows Subsystem for macOS (https://github.com/mxhm11cr/wsm): confirmed by Erlend
  9 Dec 2026 as the one he meant. Apache-2.0, C++, about 6.2k stars, active (checked 9 Dec
  2026), so its code may be ported with its notice. Runs a headless macOS virtual
  machine in the background and shows its apps as Windows windows, like WSLg; a virtual GPU
  turns Metal into Vulkan. Release 0.2.4 on 4 Dec 2026. Apple's licence terms say macOS
  is for Apple hardware only. What Apple's terms say and what the law lets Apple enforce are
  not the same thing (Erlend, 9 Dec 2026); not a blocker.
- Uncorked (https://github.com/grubwire/Uncorked): came up in the same search, not looked at.
- WSA-Next (wesmar): a community revival of Microsoft's discontinued Windows Subsystem for
  Android, on Android 15 with Google Play, runs on Windows 11 26H2.
- WSABuilds (https://github.com/MustardChef/WSABuilds): community builds of the original WSA
  with Google apps and root; its README reports crashes on newer Windows 11 builds.
- Fits: Spoke-Quadrum (machines: VMs, containers, WSL). Each would be an outside engine,
  started and shown through Roda, never built in.

## Local versioning system (need, added 9 Dec 2026)

Erlend: "also need for a local versioning system". Both kinds matter; he meant A first.

### A. Versions of ordinary files (the one he meant)

Every save is kept, and the user can go back to an earlier version of a file or folder,
like Windows File History or Time Machine. Licences checked on GitHub 9 Dec 2026.

- BitShelter (https://github.com/alexis-/BitShelter): MIT, C#, "Snapshots & Backups for
  Windows", built on Volume Shadow Copy. Small (30 stars), last push April 2024. Same language
  as Roda and permissive, so its code can be ported.
  Erlend, 9 Dec 2026: "a good fit for our upcycle approach", meaning we take it over and bring it
  back to life. What the README says: a tray Agent plus a Windows service; version history per
  file in Explorer's Previous Versions; snapshots on a flexible schedule; backups to other
  drives (zip/tar, encryption) still half done; .NET 6; "incompatible with Windows 11", and work
  on it has stopped. Its core is AlphaVSS (https://github.com/alphaleonis/AlphaVSS, Apache-2.0,
  C#, last push Feb 2024). Limits: 512 snapshots per drive, and System Protection must be
  switched on by hand per drive. The first job of an upcycle is to find out why it fails on
  Windows 11 and move it to net10.0-windows.
- Kopia (https://github.com/kopia/kopia): Apache-2.0, Go, about 15k stars, active. Snapshots
  with dedup, compression and encryption; has a GUI. Portable as ideas or run as an engine.
- restic (https://github.com/restic/restic): BSD-2-Clause, Go, about 38k stars, active.
  Snapshot backups, command line only. Good engine candidate.
- Duplicati (https://github.com/duplicati/duplicati): C#, about 15k stars, active. GitHub
  cannot read its licence ("NOASSERTION"); read its LICENSE file before using any code.
- AmviBackUp (https://sourceforge.net/projects/amvibackup/): MIT, Windows, keeps versioned
  copies and restores whole versions or single files. Not looked at further.
- FileHistoryClone (winget id tomoyukioya.FileHistoryClone): continuous versioned copies
  kept as plain files. Licence not checked.
- Windows' own File History and Shadow Copies (Previous Versions) are there to build on.
- Fits: an engine of its own (Vigil watches the PC, Indago searches it; this one keeps
  history), shown in Roda as "Previous versions" on files and folders.

### B. Code versioning on the PC itself

- Gitea (https://github.com/go-gitea/gitea): MIT, Go, about 60k stars. Full local Git
  server with a web view.
- Soft Serve (https://github.com/charmbracelet/soft-serve): MIT, Go, about 7k stars.
  A small Git server for the command line.
- Fits: Spoke-Struo (Code desktop).
