# Projects to look at for inspiration

Projects the owner has flagged to look at, and possibly be inspired by. Nothing here is decided.
Licence rule (ROADMAP.md section 5): MIT, BSD and Apache code may be ported with its notice;
GPL, LGPL and AGPL code is ideas only, or runs as a separate engine (its own .exe and repo).

## Features to look for, by Spoke (added 9 Dec 2026)

Suggestions for what to hunt for next. Licences checked on GitHub 9 Dec 2026.
The best finds are permissive (MIT, BSD, Apache), in C# or .NET, and stalled but sound:
those are the upcycles, like BitShelter.

- Shell itself: window snapping into zones (PowerToys FancyZones; PowerToys is MIT);
  virtual desktops with their own wallpaper and taskbar; a tabbed file manager with a
  "Previous versions" pane (ties to BitShelter); clipboard history that survives a reboot.
- Negotium (work): one inbox for mail and chat (Matrix, XMPP clients); local-first notes and
  tasks in the Obsidian style (Joplin: GitHub cannot read its licence, ideas only until
  checked); a PDF signer and editor.
- Struo (code): local LLM runner with a model manager (Ollama, MIT, Go); terminal with split
  panes and saved layouts; git GUI; API tester (Bruno, MIT).
- Quadrum (machines): a small QEMU front end; container dashboard; remote desktop client
  (FreeRDP, Apache-2.0); the CSV and SQL client below.
- Fruor (media): music and video library with tags and covers; podcasts; home media server
  client.
- Otium (games): one launcher over all game stores (Playnite, MIT, C#, about 15k stars; it is
  active, so ideas and code to port, not an upcycle); controller mapping.
- Vigil (watchman): disk-space map (WinDirStat is GPL-3.0, ideas only; look for MIT ones);
  temperature and fan monitor (LibreHardwareMonitor, MPL-2.0, C#); an autoruns-style
  startup checker.
- Indago (search): instant file-name search like Everything (voidtools, closed source, ideas
  only); full-text search inside documents.
- Percipio (screen): recording of a region or window (ShareX, GPL-3.0, C#, ideas only); text
  recognition on screenshots.
- Garrio (social): one reader over several networks (Mastodon, Bluesky, RSS).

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

The owner remembered "projects for running Mac apps on Windows and Android apps on Windows".
These are the likely ones (found by web search 9 Dec 2026; repos and licences not yet checked):

- WSM, Windows Subsystem for macOS (https://github.com/mxhm11cr/wsm): confirmed by the owner
  9 Dec 2026 as the one he meant. Apache-2.0, C++, about 6.2k stars, active (checked 9 Dec
  2026), so its code may be ported with its notice. Runs a headless macOS virtual
  machine in the background and shows its apps as Windows windows, like WSLg; a virtual GPU
  turns Metal into Vulkan. Release 0.2.4 on 4 Dec 2026. Apple's licence terms say macOS
  is for Apple hardware only. What Apple's terms say and what the law lets Apple enforce are
  not the same thing (the owner, 9 Dec 2026); not a blocker.
- Uncorked (https://github.com/grubwire/Uncorked): came up in the same search, not looked at.
- WSA-Next (wesmar, https://github.com/wesmar/wsa-next, MIT for its own code): Android 15 from AOSP
  on Microsoft's WSA 2407 Windows host, which still works; Google Play in its main release. Read
  11 Dec 2026; see `INSPIRATION-VALUE.md` row 54 and ROADMAP section 4, "WSA-Next, used if present".
- WSABuilds (https://github.com/MustardChef/WSABuilds): community builds of the original WSA
  with Google apps and root; its README reports crashes on newer Windows 11 builds.
- Waydroid (https://github.com/waydroid/waydroid; write-up
  https://www.opensourceprojects.dev/post/waydroid): confirmed by the owner 9 Dec 2026 as the
  Android project he meant ("It seems it is linux. Let us see what we can reuse").
  GPL-3.0, Python, about 12.7k stars, release 1.6.3 on 28 May 2026 (checked on GitHub).
  Runs a full Android 13 (LineageOS-based) in a Linux container, not a VM; apps can open as
  separate windows on the Linux desktop ("multi-window" mode). Linux only: its docs list no
  Windows or WSL route; for a VM they name QEMU with virtio-gpu 3D or GPU passthrough.
  What we can reuse: the code is GPL-3.0, so ideas only inside Roda, or Waydroid runs
  untouched as an outside engine inside a Linux machine of Spoke-Quadrum (WSL 2 or a VM),
  with its app windows shown on the Windows desktop the way WSLg shows Linux windows. The
  Android images are mostly Apache-2.0 (from AOSP) with some GPL-2.0 parts. Not checked yet:
  whether WSL 2's kernel can carry what Waydroid needs (Android's binder), which decides WSL
  against a VM. Its docs also name a paid licence as an option.
- WineDroid (https://github.com/sohzm/winedroid; added 10 Dec 2026, the owner: "can we utilize
  something like this?" for Android apps, since the status panel and the program panel are
  "android-adjacent in functionality"). GPL-3.0-only (its LICENSE file says "version 3
  only"; GitHub shows NOASSERTION), Rust, about 545 stars, last push 10 Dec 2026, not
  archived (checked on GitHub 10 Dec 2026).
  Runs Android APK files directly without booting Android: it runs the apps' DEX code
  itself, imitates Android's framework, and draws with Skia (a JIT on desktop builds). No VM
  and no Android image, so it is far lighter than Waydroid or WSA. Builds for macOS and
  Linux, plus a WebAssembly build that runs in a browser; no Windows build is documented.
  Its README calls it very early, with limited app support, and outside contributions are
  paused during a refactor.
  Browser demo tried 10 Dec 2026, 09:57 to 09:59 (https://winedroid.soham.sh/demo/, in the
  app's browser pane): five demo apps, plus a button to load your own APK; the page also
  loads icons for Flappy Bird and Dr. Driving but shows no buttons for them.
  - Calculator (OpenCalc): works, 7 x 8 gave 56, but taps given quickly were lost.
  - Files (Little File Explorer): works; a made-up Android storage with the usual
    folders, opens a folder (empty); a dark bar is drawn under the path.
  - Meditation Timer: list, detail page and the running timer all work; text on the detail
    page is cut off at the right edge.
  - Weather: opens but shows "null" everywhere. The browser build has no network: its console
    says "host HTTP transport unavailable: Function not implemented". Currency was not tried
    for the same reason.
  - The first tap on a fresh screen was often lost.
  So simple offline apps work in the browser build today; anything that needs the network
  does not.
  What we can reuse: GPL, so ideas only inside Roda; as an outside engine of Spoke-Quadrum
  it would need a Windows port, or its WebAssembly build run in Roda's shared web engine
  (which needs no port, and could show an Android app inside a panel as a first test).
  For borrowing Android's own panel design, see the next section.
  Decided 10 Dec 2026, card 2598B: WineDroid is to be **ported to native Windows x64** in a
  fork of our own, as a component: GPL-3.0-only, its own repo and process, an outside engine
  under Spoke-Quadrum, never a DLL inside Roda (the owner: "If we want to use it as component,
  it needs to be B"; A, its Linux build in WSL 2, was not chosen: "To test? We already did
  that"). The work found in its source on 10 Dec 2026 (about 340,000 lines of Rust):
  - the JIT's memory calls (`jit.rs`, Unix `mmap`): small, or the JIT off at first;
  - the apps' sandboxed file system on Unix file calls (`capability_fs.rs`, through
    `rustix`): the biggest part; `cap-std` does the same on Windows (licence to be checked);
  - SQLite's file locks (`capability_sqlite.rs`, Unix `fcntl`): medium;
  - FFmpeg: optional, left out at first;
  - test setups that make Unix links: skipped on Windows.
  Skia, wgpu, winit, cpal, softbuffer and Cranelift already support Windows; the network
  code uses Rust's standard sockets. Bug fixes are offered back upstream, as for every
  borrowed project. Card 2599B (10 Dec 2026): the fork starts as a **private repo of our
  own** (a copy with WineDroid's history, not a GitHub fork, which would have to be public),
  "to start with, to test the idea"; it may go public later. Fixes go upstream as patches;
  GitHub Actions are switched off while it is private. Card 2600A (10 Dec 2026): the repo is
  **Erlbon/winedroid**, keeping the upstream name while it is a private test (a GitHub repo
  can be renamed later, and the old address forwards).
- Fits: Spoke-Quadrum (machines: VMs, containers, WSL). Each would be an outside engine,
  started and shown through Roda, never built in.

## Android's own panels, taken from its code: AOSP (added 10 Dec 2026)

The owner, 10 Dec 2026: the status panel and the program panel are "android-adjacent in
functionality"; "also add the idea about using android gui ideas directly from the code".

The idea: take the GUI ideas straight from Android's source instead of copying them from
screenshots. The Android Open Source Project (https://source.android.com) is Apache-2.0
for most of its code, so under the borrowing rule its code can be ported with its notice.
Licence headers are to be checked file by file when porting; some parts of AOSP carry
other licences.

- Where in AOSP:
  - SystemUI (`frameworks/base/packages/SystemUI`): the quick-settings tiles (a grid of
    toggles the user can reorder, add and remove), the notification shade (notifications
    grouped by app, swiped away, expanded in place), heads-up notifications, the brightness
    slider, media controls in the shade, the volume dialog and the power menu.
  - Launcher3 (`packages/apps/Launcher3`): the app drawer (all apps A to Z with a search at
    the top), folders, the favourites row and widgets.
- What it maps to in Roda:
  - status panel: quick-settings tiles, the notification shade, media controls, brightness
    and volume;
  - program panel: the app drawer, its search, folders, the favourites row.
- How: Android's code is Java and Kotlin, drawn with Android's own views or Jetpack
  Compose, so nothing runs as it is. Porting means reading its data model and behaviour
  (how tiles are listed, ordered, saved and edited; how notifications are grouped and
  ranked) and writing it again in C# and WPF, with the AOSP notice in Roda's notices.
  The look is ideas; the rules and the model are what is worth porting.
- Not looked at yet: which classes hold the tile model and the notification grouping, and
  the exact licence header on each.
- Fits: the status panel and the program panel, in Roda itself (Apache-2.0, so no engine
  needed). WineDroid (previous section) is the other half: Android apps themselves, which
  stays an outside engine.

## CSV and SQL client (need, added 9 Dec 2026)

The owner: "some kind of csv/sql client for the Spoke-Quadro interface against databases. Since
this is what I work with daily, I would also like it to become good." He will put effort in.
Filed under Spoke-Quadrum (he wrote "Quadro"). Licences checked on GitHub 9 Dec 2026.

### Upcycle candidate

- SQL Notebook (https://github.com/brianluft/sqlnotebook): MIT, C#, about 650 stars, last
  push March 2026. Notebook-style SQL over imported CSV, Excel and databases, on SQLite.
  Same language as Roda and permissive, so the closest thing to a base to take over.

### Building blocks (all permissive)

- DuckDB (https://github.com/duckdb/duckdb, MIT) through DuckDB.NET
  (https://github.com/Giorgi/DuckDB.NET, MIT, C#): SQL straight on CSV, Parquet and JSON
  files, fast on millions of rows, and can attach PostgreSQL, MySQL and SQLite. The engine
  for the CSV half.
- DuckLake (https://github.com/duckdb/ducklake): MIT, a DuckDB extension, about 3.4k stars,
  active. The owner, 9 Dec 2026: "why not put ducklake in it?" Yes. A data lake format: the
  data sits as Parquet files in a plain folder, and a small catalog database (DuckDB, SQLite or
  PostgreSQL) records every change. That gives snapshots and time travel (query a table as it
  was last week), and transactions over many files. Use: an opt-in local "workspace" where
  pulls from databases and saved results are kept as versioned tables (CSV stays the main
  file; see "CSV stays the main local file"). It also links to the
  local versioning need below (versions of data, not just of files).
  the owner, 9 Dec 2026: "Ducklake looks like a shoo-in, unless there are reasons not to."
  No reason not to; five things to design for:
  1. Only DuckDB reads it. Databricks and Snowflake will not open a DuckLake, so sharing
     goes out as Parquet or CSV (both read everywhere).
  2. Time travel keeps old files. The folder grows until old snapshots are expired, and many
     small writes make many small files that need merging. The client needs a cleanup
     setting (keep N days) from the start.
  3. A DuckDB-file catalog takes one writer at a time. Fine for one person; a shared
     workspace would need a PostgreSQL catalog.
  4. Sensitive/work data on a laptop. Local copies of regulated data may break
     organisational rules. Keeping results in the workspace must be a choice per connection,
     and the folder should be encrypted.
  5. The repo has no releases; it ships as a DuckDB extension downloaded on INSTALL. Roda
     should pin the DuckDB version and ship the extension itself, so it works offline.
- Microsoft.Data.SqlClient (https://github.com/dotnet/SqlClient, MIT): SQL Server.

### Drivers for the databases the owner works with

The owner, 9 Dec 2026: "I work with databricks, snowflake, MSSQL, IBM Netezza, Oracle - but
anything can happen." So: these five first, and a way in for anything else. Checked on GitHub
9 Dec 2026.

- MSSQL: Microsoft.Data.SqlClient (MIT, C#), above.
- Snowflake: Snowflake Connector for .NET (https://github.com/snowflakedb/snowflake-connector-net),
  Apache-2.0, C#, active.
- Databricks: Apache Arrow ADBC (https://github.com/apache/arrow-adbc), Apache-2.0, has a C#
  Databricks driver (csharp/src/Drivers/Databricks), active. ADBC moves results as Arrow
  columns, which suits big result sets and DuckDB.
- Oracle: Oracle's managed .NET driver (Oracle.ManagedDataAccess.Core on NuGet). Free to ship,
  but under Oracle's own licence, not an open-source one; read its terms before bundling.
- IBM Netezza: no open .NET driver found. IBM ships an ODBC driver (closed). IBM's own open
  drivers are nzgo (https://github.com/IBM/nzgo, MIT, Go) and nzpy
  (https://github.com/IBM/nzpy, Apache-2.0, Python): readable code for the wire protocol, if
  we ever write our own.
- Anything else: ODBC through System.Data.Odbc (part of .NET, MIT) reaches every database
  that has an ODBC driver, and ADBC covers more over time (BigQuery and Flight SQL already).
- CsvHelper (https://github.com/JoshClose/CsvHelper) and Dapper
  (https://github.com/DapperLib/Dapper): GitHub cannot read their licences; read the
  LICENSE files before use.

### Yardsticks (ideas, and code where the licence allows)

- DBeaver (https://github.com/dbeaver/dbeaver): Apache-2.0, Java, about 53k stars. The feature
  yardstick: every database, schema browser, ER diagrams, data compare, import and export.
- Azure Data Studio (https://github.com/microsoft/azuredatastudio): MIT, TypeScript, archived
  (retired by Microsoft). Notebooks, query plans, dashboards. Code is free to take.
- Tad (https://github.com/antonycourtney/tad): MIT, TypeScript. Fast CSV/Parquet viewer on
  DuckDB with pivots.
- Harlequin (https://github.com/tconbeer/harlequin): MIT, Python. Terminal SQL IDE on DuckDB.
- Antares SQL (https://github.com/antares-sql/antares) and Sqlectron
  (https://github.com/sqlectron/sqlectron): MIT, small SQL clients.
- VisiData (https://github.com/saulpw/visidata): GPL-3.0, Python, ideas only. The owner: "an
  interesting reference in that regard, but not really bullseye". Ideas: everything from the
  keyboard, a column's frequency table in one key, quick pivots and joins, opens almost any
  file type.
- Ideas only (GPL or unclear licence): DbGate (GPL-3.0), HeidiSQL (GPL-2.0), Beekeeper
  Studio, DB Browser for SQLite, SQLiteStudio. SmoothCSV, which the owner already uses.

### Features to aim for

- One window for files and databases: open a CSV and query it with SQL, join it to a table.
- Big files without waiting: stream, never load all of a 2 GB CSV into memory.
- Grid: sort, filter, freeze columns, copy as CSV / Excel / INSERT statements.
- Column profile: count, distinct, nulls, min / max, top values.
- Editor: autocomplete from the schema, format SQL, run the statement under the cursor.
- Query history kept across sessions, saved queries, results kept in tabs.
- Schema browser; compare two tables or two result sets.
- Import and export between CSV, Excel, Parquet and database tables.
- Opt-in workspace on DuckLake: a database pull or saved result can be kept as a versioned
  table with time travel; CSV files stay as they are.
- Connections kept in Windows Credential Manager, never in a plain file.

### CSV stays the main local file (the owner, 9 Dec 2026)

"I like the idea of keeping csv as the main files locally. that suits my idea of thinking."
Local data lives as CSV files the user can open anywhere. DuckDB queries them in place.
With DuckLake (decided 9 Dec 2026, A): CSV files are the truth and DuckDB queries them in
place. DuckLake (Parquet) is an opt-in workspace for what needs versions, such as pulls from
the work databases and saved results; anything in it can be exported back to CSV.

## Spreadsheet: an Excel alternative (need, added 9 Dec 2026)

The owner: "We do need some kind of excel alternate". Sits with the CSV and SQL client: the same
CSV files, opened as a sheet with formulas, or queried with SQL. Licences checked on GitHub
9 Dec 2026.

### Upcycle candidate

- ReoGrid (https://github.com/unvell/ReoGrid): MIT, C#, about 1.6k stars, last push Sept
  2026. A spreadsheet control for WinForms and WPF with formulas, cell styles, charts and
  xlsx. The only real .NET base found; quiet, so an upcycle fit.

### Engines and file libraries (permissive)

- IronCalc (https://github.com/ironcalc/IronCalc): Apache-2.0, Rust, about 4.3k stars,
  active. A spreadsheet engine with Excel formulas and xlsx. Would run as an engine (own
  process) or through a C binding, since Roda stays C#.
- ClosedXML (https://github.com/ClosedXML/ClosedXML, MIT, C#), NPOI
  (https://github.com/nissl-lab/npoi, Apache-2.0, C#), ExcelDataReader
  (https://github.com/ExcelDataReader/ExcelDataReader, MIT, C#) and the Open XML SDK
  (https://github.com/dotnet/Open-XML-SDK, MIT, C#): reading and writing .xlsx, so work
  files come in and go out as Excel.

### Yardsticks

- Grist (https://github.com/gristlabs/grist-core): Apache-2.0, TypeScript and Python. A
  spreadsheet that is really a database: typed columns, formulas per column, linked tables.
  Closest to "CSV plus SQL" thinking.
- Univer (https://github.com/dream-num/univer): Apache-2.0, TypeScript, about 33k stars.
  Full Excel-like sheet in the browser; could sit inside Roda's web engine.
- Luckysheet (MIT, archived; Univer is its successor) and x-spreadsheet (MIT, quiet): small
  web sheets.
- LibreOffice Calc: the full-size yardstick (LibreOffice is MPL-2.0; GitHub shows its
  mirror as GPL-3.0). ONLYOFFICE (AGPL-3.0) and Gnumeric: ideas only. HyperFormula: GitHub
  cannot read its licence (GPL or paid, as far as known), ideas only.

### Direction: ReoGrid + Grist (the owner, 9 Dec 2026)

"Reogrid + Grist is looking like what I want." ReoGrid gives the sheet on screen (C#,
upcycled); Grist gives the model behind it: typed columns, one formula per column instead of
per cell, and tables linked to each other. Grist is Apache-2.0 but written in TypeScript and
Python, so its ideas and logic are ported to C#, not its code dropped in. Grist keeps a
document as one SQLite file; Roda keeps CSV as the truth (decision A above), so column types,
column formulas and links go in a small side file next to the CSV.

### Features to aim for

- Open a CSV as a sheet and save it back as plain CSV, formulas kept in a side file.
- Excel formulas people already know (SUM, VLOOKUP/XLOOKUP, IF, pivots).
- Pivot tables and filters; a chart from a selection.
- Import and export .xlsx without losing data.
- Switch between sheet view and SQL view on the same file.

## Info screen on an old Android phone: PhoneBox (added 9 Dec 2026)

The owner: "something I want to approach - to use an old android phone as an infoscreen - like a
'info room'".

- Link: https://ersinkoc.github.io/phonebox/ (repo https://github.com/ersinkoc/phonebox)
- Licence: MIT (checked on GitHub 9 Dec 2026), so its code can be ported with its notice.
- Size: about 14.4k stars, about 1,160 commits; release 0.10.20 on 8 Dec 2026; active.
- How it works: the phone runs a full-screen Android app (Kotlin + WebView) that only shows
  widgets written in plain JavaScript. The PC runs a .NET 10 agent (tray icon, settings page
  on 127.0.0.1) that collects the data and holds the credentials and commands; the phone
  only asks for actions by ID. They talk over USB (adb reverse, pinned TLS) or, if switched
  on, over Wi-Fi or Tailscale (HTTPS, pinned certificate, paired key). Webhooks and MQTT for
  automation.
- Phone: Android 5.0 and newer (6 or newer recommended); sideloaded APK, no app store.
- PC: Windows 10/11 x64 and ARM64, Linux, macOS. The Windows agent is not signed yet.
- Features: PC stats (CPU, GPU, RAM, disks, network, processes, Docker); media and volume
  controls; clocks, weather, calendars, notes, timers; Home Assistant; AI coding quotas and
  sessions; rules that switch pages on events (a call, a waiting AI session); a 12 x 6 grid
  with pages, portrait and landscape, and a layout editor in the browser.
- Why it fits Roda: the agent is .NET 10, the same target as Roda, and the widgets are plain
  JavaScript, which suits Roda's shared web engine. Roda could be the PC side (the shell
  already knows the clock, alerts, media and programs), and the old phone becomes a second
  screen for the "info room".
- Not yet read: setup and guide docs (keep-awake, charging, mounting an always-on phone).
- Fits: the shell itself, with data from Vigil (PC health) and Fruor (media).

## Containers: Kiri, a Docker Desktop replacement (added 9 Dec 2026)

The owner: "Add Kiri - rust docker desktop replacement".

- Link: https://github.com/libracoder/kiri (write-up: https://www.opensourceprojects.dev/post/kiri)
- Licence: Apache-2.0 (checked on GitHub 9 Dec 2026). Its Linux guest kernel is GPL-2.0, and
  the Kiri name and logo are not covered.
- Size: about 17k stars, about 540 commits; release 0.3.2 on 7 Dec 2026; active.
- What: a container runtime in Rust that speaks the Docker Engine API, so the docker command,
  Compose and buildx work unchanged. Has its own window for containers, images, volumes and
  networks.
- How: on Windows it needs WSL 2; on macOS one small Linux VM with a Rust agent as PID 1; on
  Linux straight on the host. No dockerd, containerd or runc.
- Beyond Docker Desktop: Linux machines, local HTTPS names (name.kiri.local), sleeps when
  idle, imports from Docker Desktop and OrbStack, public share links, single-node Kubernetes
  (k3s), USB passthrough (beta). Free for work use, where Docker Desktop is paid for larger
  companies. Its own speed numbers (container start in milliseconds, far ahead of Docker
  Desktop) are the project's and not checked.
- Fits: Spoke-Quadrum (machines: containers). Rust, so it runs as an engine of its own and
  Roda talks to it over the Docker API; Roda stays C#. Its window is the yardstick for
  Quadrum's container dashboard.

## Identity: Leapp, for Spoke-Ego (added 9 Dec 2026)

The owner: "This one seems to be made for the new Spoke-Ego" (ROADMAP.md section 3z).

- Link: https://github.com/Noovolari/leapp (write-up: https://www.opensourceprojects.dev/post/leapp)
- Licence: MPL-2.0 (checked on GitHub 9 Dec 2026). MPL is copyleft per file: its own files
  stay MPL and open, the rest of a program can have any licence. Fine for Spoke-Ego, which
  has a licence of its own.
- Size: about 1.8k stars, about 3,700 commits; last push Nov 2026, but the last release is
  0.26.1 from June 2024, so it is slow now.
- Stack: Electron and TypeScript; also a CLI, browser extensions and plugins.
- What: makes, stores and rotates short-lived cloud credentials for many accounts at once.
  Secrets kept encrypted in the system's own vault (the repo has a DPAPI part for Windows).
  AWS first: AWS single sign-on sessions set up by themselves, several AWS consoles open
  side by side, straight into EC2 machines. Azure appears in its tags.
- What Spoke-Ego takes from it: short-lived tokens handed out while the long-lived secret
  stays in the store; rotation without the user noticing; sessions pulled in from a
  company's single sign-on; a CLI so scripts ask the store instead of keeping keys.

## Code room: PI-Desktop (added 9 Dec 2026)

The owner: "This seems to be something like we are doing with Rooms-Code" (the Code room,
ROADMAP.md 2530A; Spoke-Struo).

- Link: https://github.com/vastsa/PI-Desktop (write-up: https://www.opensourceprojects.dev/post/pi-desktop)
- Licence: LGPL-3.0 (checked on GitHub 9 Dec 2026), so ideas only for Roda; could run as
  an outside program.
- Size: about 8.5k stars, about 7,400 commits; 0.25.0-beta.3 on 9 Dec 2026; very active.
- Stack: Electron, a Rust core, TypeScript and React; the agent engine is the "pi" coding
  agent.
- What: a local-first desktop for AI coding agents. Projects hold sessions; sessions are
  kept, pinned, archived, branched and searched. Subagents and an orchestrator run worker
  sessions side by side. Modes: Agent, Plan, Goal (a locked goal with acceptance criteria).
  Allow / Ask / Deny for every tool request. Any model: OpenAI, Anthropic, Ollama, LM Studio,
  local ones, switched per session. Imports sessions from Claude Code, Codex, OpenCode. A
  web view on the local network lets a phone carry on a session (off by default). Keys in
  the system keychain, no telemetry, no account.
- Ideas for the Code room: Project, then Session, then Agent as the layout; Goal mode;
  Allow / Ask / Deny tying in with Spoke-Ego's approvals; importing sessions from other
  tools; the phone view (compare PhoneBox).

## Screenshot compression: Caesium (added 9 Dec 2026)

The owner: "This seems especially well for the compression of screenshots" (Spoke-Percipio).

- Links: https://github.com/Lymphatus/caesium-image-compressor (the app; write-up
  https://www.opensourceprojects.dev/post/caesium-image-compressor) and
  https://github.com/Lymphatus/libcaesium (its engine).
- Licences (checked on GitHub 9 Dec 2026): the app is GPL-3.0 (C++ and Qt), ideas only.
  The engine, libcaesium, is Apache-2.0, written in Rust with a C interface, so Roda can call
  it from C# and ship it with its notice.
- Size: the app about 6.5k stars, last release 2.8.5 in May 2025; libcaesium last push
  Sept 2026.
- What: shrinks JPG, PNG, WebP and TIFF files while keeping them looking the same; can also
  scale them down. Lossless or lossy, quality chosen by the user.
- Use in Percipio: compress each screenshot as it is saved (PNG made smaller without loss,
  or WebP for sharing), a size setting per save folder, and a "make smaller" action on any
  picture in the file manager.

## Local versioning system (need, added 9 Dec 2026)

The owner: "also need for a local versioning system". Both kinds matter; he meant A first.

### A. Versions of ordinary files (the one he meant)

Every save is kept, and the user can go back to an earlier version of a file or folder,
like Windows File History or Time Machine. Licences checked on GitHub 9 Dec 2026.

- BitShelter (https://github.com/alexis-/BitShelter): MIT, C#, "Snapshots & Backups for
  Windows", built on Volume Shadow Copy. Small (30 stars), last push April 2024. Same language
  as Roda and permissive, so its code can be ported.
  the owner, 9 Dec 2026: "a good fit for our upcycle approach", meaning we take it over and bring it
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

## Design principles: elementary OS (added 11 Dec 2026)

The owner, 11 Dec 2026: "We can steal, I mean borrow, some principles from elemental desktop for
Linux. The pitfalls that I see is getting too close to other os's, even if it is an outdated
look, mainly apple os."

- elementary OS (https://elementary.io) is a Linux system with its own desktop, Pantheon. Its
  code is GPL, so ideas only. Its Human Interface Guidelines (https://docs.elementary.io/hig)
  state no licence on the pages read; they are paraphrased, not copied.
- Taken: the principles (design is how it works, concision, sane defaults, no manual needed, no
  setup before use, always saved, undo instead of a warning, bottom line first, icon rules).
  Written into `docs/design.md`, section 1.
- Not taken: the look. Roda's look is its own (art deco, `docs/design.md`).

## Old desktops (added 11 Dec 2026)

The owner, 11 Dec 2026: "Note that I am a fan of outdated and ancient os desktops and technology.
Like the new stepped wedge volume control. Picking stuff from beos and the likes are on the
table." The rule is in `docs/design.md`, section 1: take parts and make them Roda's.
made Roda's. Overlap with any system is fine; what a company owns in law (names, logos,
registered designs, its icons, fonts and sounds) stays out (the owner, 11 Dec 2026).

Licences below are from memory and are to be checked before any code is ported; until then,
ideas only.

- BeOS and Haiku (https://www.haiku-os.org; Haiku's own code is mostly MIT, to check per
  file): the yellow title tab only as wide as the title, which slides along the window's top;
  the Deskbar, one corner box holding the programs menu, the tray, the clock and the running
  programs (worth a look for the one-switcher question); stacked windows as tabs; vector icons
  in a small format of their own (HVIF) with a fixed light and angle; Tracker's live queries
  (Roda's file finder already reads the NTFS table directly).
- Amiga Workbench (proprietary): screens that slide down to show the one behind; the drawer
  as a folder; strong, few colours.
- OS/2 Warp, the Workplace Shell (proprietary): everything is an object with a settings
  notebook; drag a colour or a font onto any part to change it.
- RISC OS (Apache-2.0 since 2018, to check): the icon bar along the bottom, devices on the
  left and running programs on the right; the middle mouse button for menus.
- SGI IRIX, 4Dwm and the Indigo Magic desktop (proprietary): desks (virtual desktops) with
  names; bevelled, sculpted controls.
- CDE (LGPL since 2012, to check): the front panel with its workspace switch in the middle,
  which matches Roda's desktop button in the middle of the menu bar.
- GEM (FreeGEM, GPL, to check) and QNX Photon (proprietary): looked at for ideas only.
- Old hardware: hi-fi level meters, stepped attenuators and dials, as the volume control's
  stepped wedge already does (3ag).

## Program updater: GithubLauncher (added 17 Dec 2026)

The owner, 17 Dec 2026: "Add this one for ideas for the program updater we have in program menu".
Roda's own updater is the Spokes page with `spokes.json` (ROADMAP 3011A: Update, Update all,
Check now; 2319A and 3342A for the checksum rules).

- Link: https://github.com/SirDiabo/GithubLauncher
- Licence: MIT (checked on GitHub 17 Dec 2026), so code may be used with its notice.
- Status: archived. Last release 26 Jun 2026, last push 23 Nov 2026; about 2,080 stars. The
  README names a maintained fork, Quiver Launcher (tgeorgiadis/quiver-launcher), not looked at.
- Stack: C# on .NET 9, Avalonia (from the .axaml files).
- What: one window that downloads, installs, updates and starts programs published as GitHub
  releases. Files seen but not read: `Services/GameManager.cs` (download and install),
  `Services/CLIHandler.cs` (command line), `Services/ShortcutHelper.cs` (shortcuts),
  `Services/AppSettings.cs`; self-updates are throttled through an `update_check.json` with a
  `LastCheckTime`.
- Why it was archived (the author's own words, paraphrased): keeping the list of apps up to
  date by hand became too much work. That is the same cost as keeping `spokes.json` current.
- Ideas to look at, none of them checked in the code: a command line for install and update
  (compare `/ctl parts`); desktop shortcuts for a part; a stored "last looked" time that stops
  repeated checks (Roda already has "last looked", 3011A); a way to add a part from a GitHub
  address, so the list is not only Roda's; how it picks the right asset from a release.
- Not taken from it: the code was not read, so nothing is ported. Its checksum handling is not
  known; Roda's rules (2319A, 3342A) stay.

## Program updater: Wintainium (added 17 Dec 2026)

Found in a GitHub search on 17 Dec 2026 for the updater idea above; the owner picked it from the list.

- Link: https://github.com/Ay1man2/Wintainium
- Licence: GPL-3.0 (checked on GitHub 17 Dec 2026), so ideas only for Roda.
- Size: C#, about 19 stars, created 15 Nov 2026, last push 14 Dec 2026. The README says it is a
  personal project shared as it is and not maintained for others.
- What (from the README; the code was not read): keeps hand-installed Windows programs
  (emulators, PC ports, mods, tools) up to date from their release pages. Sources: GitHub,
  GitLab, Gitea and Forgejo (Codeberg), itch.io, Dolphin's update feed and some project
  servers. It starts the right kind of update per program: run the vendor's installer, start
  the program so its own updater runs, download an installer and ask first, unpack a zip over
  the folder after backing it up, download only, or open the release page.
- Checks named in the README: https only; the plain file name from the release, so a release
  cannot write elsewhere; downloads checked against a SHA-256; links open only if they are
  https; when Windows Security removes a download it shows the detection name and the
  published hash. Lookups are cached for an hour; an optional token is kept with DPAPI.
- Ideas for the Spokes page: an update method per part (zip over the folder with a backup,
  the part's own installer or updater); a Scan button that finds programs on the PC that Roda
  has a part for; adding a part from a GitHub, GitLab or Forgejo address; releases with no
  program inside (a patch, a data pack) tracked by the release installed; the antivirus note.
  Roda has the checksum rules already (2319A, 3342A) and "last looked" (3011A).

## Program updater: LocalDesktopStore (added 17 Dec 2026)

Found in the same search; the owner picked it.

- Link: https://github.com/SysAdminDoc/LocalDesktopStore
- Licence: MIT (checked on GitHub 17 Dec 2026), so code may be used with its notice.
- Size: C#, about 6 stars, created 25 Apr 2026, last push 14 Sep 2026. Small and young.
- What (from the README; the code was not read): turns the GitHub releases of one account, or
  of several trusted owners, into a catalog of Windows programs to install or update.
  It sends each release through the right path: MSI, MSIX, App Installer, Inno Setup, NSIS,
  an installer program or a portable zip. It checks SHA-256 files beside the release, asks
  for a trusted Authenticode signature on MSI and EXE packages, and remembers each
  publisher so a changed signer is noticed. Background checks notify and never install.
  It updates itself through Velopack.
- Ideas for the Spokes page: choosing the install path from the kind of file in a release;
  pinning the publisher of a part across updates; notify-only background checks. Roda's
  parts are checked by checksum or GitHub's fingerprint (2319A, 3342A); a signature check
  is not in Roda.
- Velopack (https://github.com/velopack/velopack, MIT, C#, about 2.5k stars, pushed 14 Dec
  2026) is the update framework it uses, with delta updates and rollback. It would be for
  Roda's own update, not for its parts; not looked at beyond its GitHub page.

## Web apps in the Programs menu: Everything (added 21 Dec 2026)

The owner, 21 Dec 2026: "Add this repo to candidates for download", then, after seeing that these
are web apps: "We should at least think of a way to add web apps to the start menu. Either
marking them or making a second tab." Not a program updater source after all: there is nothing
to download or compare.

- Link: https://github.com/HeyPuter/everything
- Licence: MIT (checked on GitHub 21 Dec 2026; the repo as a whole, not each app).
- Size: JavaScript, about 11,200 stars, created 13 Oct 2026, last push 18 Dec 2026.
- What (from the README; the code was not read): a monorepo of about 50 browser apps that
  rebuild paid software: Office (Spreadsheet, Documents, Presentation, PDF, Notes), Collaboration
  (Meetings, Email, Calendar), Creative (Photo Studio, Video Studio, Vector Studio, Audio and
  Music Studio, 3D), Engineering (CAD, Parametric, Circuits), Productivity, Finance, Business,
  Developer Tools and Games (Chess, Backgammon, Checkers, Solitaire, Sudoku). Run from source with
  Node 22.12 or newer (`npm install`, `npm run dev`); no installers or release files seen.
- Checked 21 Dec 2026: 48 demo addresses under `*.puter.com`, all answered HTTP 200; Notes,
  Spreadsheet and CAD link a web app manifest (the other 45 were not looked at). Expenses, Assets
  and Property Management have no demo in the README. Not checked: sign-in needs, offline use,
  how they run in WebView2, the licence of each app, how long the addresses stay up.
- What it means for Roda: Roda has no web-app support in the Programs menu. It has a Web page
  room on Roda's shared WebView2 (1966D, 2277B) and, for the cloud consoles, an "Open in: Roda
  window / my browser" choice (3681C). Web apps have no version on the PC, so the updater
  (Spokes, 3011A) has nothing to check; an entry is an address plus a name and an icon.
- Ways to show them in the Programs menu, to be chosen (a decision page with mockups comes
  first, as for any change to how Roda looks):
  1. Mark them: web apps sit in the same list with a small badge on the icon, and a filter
     "Web apps".
  2. A second tab or a fourth stop on the slider (2730A-2735A, "Windows · Linux · Android"),
     so web apps have a place of their own and search still finds them everywhere.
  3. Either way: opened in Roda's window (shared WebView2) or the browser's app window (the
     person's sign-ins), as 3681C does, and a "Add a web app" button that takes an address
     and reads the name and icon from its manifest, with this repo's demos as an offered list.
- Keep / extend what we have: the Programs menu list, the Web page room and the 3681C
  choice already exist; the smallest change is an entry kind "web app" in the menu's list.
  Not decided: whether any of these apps are worth offering (they are clones of paid
  programs, their quality is not seen), or whether the idea is only for the user's own addresses.

## Rooms with tabs: Slate (added 17 Dec 2026)

The owner, 17 Dec 2026, on the Games room (Otium): tabs per area (Steam, ScummVM, DOS, ares),
each tab with its own library, programs windowed inside their tab, and other programs not
allowed to take the focus from the active tab (ROADMAP 2530A and section 3ao). Found in a GitHub
search; the owner picked it.

- Link: https://github.com/divyanshudhruv/slate
- Licence: GPL-3.0 (checked on GitHub 17 Dec 2026), so ideas only for Roda.
- Size: Rust on gpui, about 6 stars, created 16 Oct 2026, last push 12 Dec 2026; the README
  says it is under active development. Windows only.
- What (from the README; the code was not read): "browser-style tabs for every Windows app".
  Open windows become tabs in one host window. Any window can be added with a picker or by
  dragging it onto the host; a tab dragged off puts its window back on the desktop; tab sets
  can be saved and restored (running windows only); a tab shows a live preview on hover;
  Ctrl+Tab, Ctrl+1..9 and Ctrl+W work while the host has focus.
- It says it relies on Win32 window ownership, not on making windows children of the host.
  Its own listed limit: while a menu or dialog of a hosted window is open, it draws above
  the host. That is the approach suggested in the 17 Dec 2026 design talk (place the program's own
  window in the tab; no reparenting), but it is not checked in the code.
- Ideas for rooms: detach and re-attach a tab; saved tab sets per room; hover preview; the
  tab shortcuts. Related and MIT, written in C#: workspacer (https://github.com/workspacer/workspacer,
  about 1.8k stars, last push Jun 2025) and Whim (https://github.com/dalyIsaac/Whim, about 484
  stars, pushed Mar 2026), tiling window managers whose window placement code could be ported
  with a notice; neither does tabs. Not looked at beyond their GitHub pages.

## Games room: Pavise, background programs while a game runs (added 17 Dec 2026)

The owner, 17 Dec 2026, the aim for rooms: avoid extra programs that eat RAM and power. Found in
a GitHub search; the owner picked it.

- Link: https://github.com/dulaiduwang003/Pavise-Game
- Licence: GPL-3.0 (checked on GitHub 17 Dec 2026), so ideas only for Roda.
- Size: C#, about 3,100 stars, created 2 Aug 2026, last push 17 Dec 2026; about 1,000 files.
- What (from the README; the code was not read): while a game is in front, background
  programs (browsers, launchers, updaters) are told to yield: Idle CPU priority, efficiency
  mode, low disk and memory priority. It can follow the situation (release them when
  the person leaves the game) or stay strict. Programs on an allow list (voice chat,
  streaming) are left alone. What it changed is restored after play, and a diagnostic log
  records both. Settings are per game.
- Ideas for the Games room: yielding background programs while a game tab is in front, with
  an allow list and restore afterwards, instead of suspending them; per-game settings; a log
  of what was changed. Whether it works well on a normal PC is not known; not tried.

## Games room: Vela, a console-style launcher (added 22 Dec 2026)

The owner, 22 Dec 2026: "can we use some inspiration from this project?" (Games room). Choices
go on the decision page "Roda: ideas from Vela" (cards 3980-3985, outside the repo).

- Link: https://github.com/novaprod/Vela
- Licence: MIT, plain, no AI exclusion (LICENSE read on GitHub 22 Dec 2026). Code may be
  ported with its notice in THIRD-PARTY-NOTICES.md.
- Size: Rust (about 440 KB) and Svelte (about 270 KB) on Tauri; 1 star; pushed 22 Dec 2026;
  version 1.9.2 per its CHANGELOG. Very new, quality not checked; not run.
- What (README, CHANGELOG and the first 70 lines of `session.rs`, `library/info.rs` and
  `library/live.rs`; the rest of the code was not read): a controller-first home screen
  over Steam, Epic, GOG, Xbox, EA, Ubisoft, Battle.net, Riot and hand-added programs.
  A Home button works over any running game (resume, close game, volume, switch app,
  sleep; hold it to go home). `session.rs` starts a game, finds its processes, notices
  when it ends and counts play time; it notes what was already running at launch so only
  new processes can be the game. A game page shows description, requirements, reviews,
  players online, news, achievements and a short trailer from public Steam data, with no
  account; only the game's number leaves the PC; cached an hour, stale text served when a
  refresh fails. Nine home layouts and six themes with a live preview. In Windows apps
  the stick moves the pointer, there is an on-screen keyboard, the D-pad goes to the
  control that lies that way, and there is a "try your controller" page. Updates wait
  until the game ends.
- Ideas for the Games room: Home menu over a running game; play time and close-game from
  process tracking (the Playnite entry above is the other reference); an account-free game
  page; more store tabs; controller extras. Roda's own Games code was not compared in
  detail.
- Rust: its code cannot go into Roda's C# directly. The Windows calls it makes (process
  snapshots, window focus) have direct C# equivalents, so porting means reading its logic.
