# What the inspiration projects are worth to Roda

A quick rating of every project in `INSPIRATION.md`: what it brings, how much that is worth,
and what it costs. Then the feature gaps the same projects show. Written 9 Dec 2026. Nothing
here is decided.

How to read it:
- **Value**: high / medium / low, tied to the roadmap or to the owner's daily work (Databricks,
  Snowflake, MSSQL, IBM Netezza, Oracle; CSV as the main local file; the CSV/SQL client and
  the ReoGrid + Grist sheet).
- **Effort**: Claude working time for the first useful slice, as the owner sizes things:
  small (under 2 min), medium (up to 10 min), large (over 10 min). The whole feature is
  always more.
- **Route**: *port code* (MIT, BSD, Apache: used or ported with its notice), *engine only*
  (GPL, LGPL, AGPL, MPL: its own process, ROADMAP.md section 5), *ideas only*, or *own
  licence* (neither open nor GPL; read the terms).
- Facts (licence, language, stars, last push) were checked on GitHub on 9 Dec 2026 with the
  GitHub API (row 58 on 10 Dec 2026; row 59 is AOSP, which is not on GitHub). Rows 60-66 (Android on Linux, 11 Dec 2026)
  are from Claude's knowledge up to mid-2026 and were not checked on GitHub: their licences say "to check". What was not found is written "not found".

## Do these first

1. **DuckDB.NET with DuckDB**: open a CSV and query it with SQL in place. The core of the
   CSV/SQL client, MIT, C#, one NuGet package. Medium.
2. **Microsoft.Data.SqlClient and System.Data.Odbc**: MSSQL straight away, and through ODBC
   every database with an ODBC driver, which covers Netezza (IBM's ODBC driver) and Oracle
   until Oracle's own driver terms are read. Both MIT, part of .NET's world. Medium.
3. **Snowflake Connector for .NET and the ADBC Databricks driver**: the other two daily
   databases, both Apache-2.0 and C#. Medium each.
4. **ClosedXML**: send any result or CSV out as .xlsx, and read .xlsx in. MIT, C#. Medium.
5. **Kiri in the container reader (1953B)**: Kiri speaks the Docker Engine API, so the
   planned Docker.DotNet reader sees it with almost no code; one more name in the list of
   container programs. Small. (Lower value than 1-4, but nearly free.) Built 16 Dec 2026 with 1953B, not merged:
   Roda reads Kiri on its pipe `\\.\pipe\kiri` (from `libracoder/kiri`, `docs/features.md`) and starts it with
   `kiri-win.exe`; no library was needed. Not run against a real Kiri.

Items 1-4 together are a first CSV/SQL client: one window, a CSV or a database on the left,
SQL in the middle, a grid below, export to CSV or xlsx. DuckLake (opt-in workspace, decision A)
and the ReoGrid sheet come right after, on top of it.

## The table

Sorted by value, then by the lowest effort.

| # | Project | What it brings to Roda | Value | Effort | Route | Spoke or room |
|---|---|---|---|---|---|---|
| 1 | DuckDB + DuckDB.NET (MIT, C#; DuckDB.NET 735 stars, pushed 9 Dec 2026) | SQL straight on CSV, Parquet and JSON without loading them; joins a CSV to a database pull; attaches SQLite, PostgreSQL, MySQL | high: the engine for the CSV half; CSV is the main local file | medium: NuGet package and a query window | port code (library) | Quadrum, CSV/SQL client |
| 2 | Microsoft.Data.SqlClient (MIT, C#, pushed 9 Dec 2026) | MSSQL connections, schema reads, bulk copy | high: MSSQL daily | medium: library, connection dialog | port code (library) | Quadrum, CSV/SQL client |
| 3 | System.Data.Odbc (part of .NET, MIT) | Any database with an ODBC driver: Netezza through IBM's closed ODBC driver, Oracle as a fallback | high: the only route to Netezza found | medium: library; the user installs the vendor's driver | port code (library) | Quadrum, CSV/SQL client |
| 4 | Snowflake Connector for .NET (Apache-2.0, C#, 209 stars, pushed 9 Dec 2026) | Snowflake connections, including its sign-in methods | high: Snowflake daily | medium: library | port code (library) | Quadrum, CSV/SQL client |
| 5 | Apache Arrow ADBC, C# Databricks driver (Apache-2.0, pushed 9 Dec 2026) | Databricks SQL with results as Arrow columns, which DuckDB reads without copying row by row | high: Databricks daily; big results | medium: library; how mature the C# driver is: not found | port code (library) | Quadrum, CSV/SQL client |
| 6 | ClosedXML (MIT, C#, 5.8k stars, pushed 21 Oct 2026) | Write and read .xlsx with styles; results out to colleagues as Excel | high: work files come and go as Excel | medium | port code (library) | Quadrum, CSV/SQL client and the sheet |
| 7 | DuckLake (MIT, C++, 3.4k stars, pushed 9 Dec 2026) | Versioned tables with time travel in a plain folder; the opt-in workspace of decision A | high: decided 9 Dec; versions of data | medium once DuckDB is in: ship the extension, attach a folder, a "keep N days" cleanup | port code (extension shipped with Roda) | Quadrum, CSV/SQL client |
| 8 | Oracle.ManagedDataAccess.Core (Oracle's own licence) | Oracle connections without an Oracle client install | high: Oracle daily | medium: library; terms must be read before bundling | own licence | Quadrum, CSV/SQL client |
| 9 | CsvHelper (MS-PL or Apache-2.0, dual; C#, pushed 6 Dec 2026) | Writing CSV back exactly (quoting, culture), reading the sheet's CSV with its side file | high: CSV is the truth | medium | port code (Apache-2.0 side of the dual licence) | Quadrum and the sheet |
| 10 | Tad (MIT, TypeScript, 3.5k stars, pushed 7 Dec 2026) | How a fast CSV/Parquet viewer on DuckDB does pivots and column views; its SQL for pivots can be read and ported | high: the viewer half of the client | medium: read and port the pivot logic to C# | port code (ideas and logic) | Quadrum, CSV/SQL client |
| 11 | PhoneBox (MIT, JavaScript and a .NET 10 agent, 14.5k stars, pushed 9 Dec 2026) | An old Android phone as an info screen; the PC agent is .NET 10 like Roda; widgets in plain JavaScript | high: the owner's "info room" | medium to run its agent beside Roda; large to make Roda the PC side | port code | the shell (info room), data from Vigil and Fruor |
| 12 | ReoGrid (MIT, C#, 1.6k stars, pushed 3 Sep 2026) | The sheet on screen: cells, formulas, styles, charts, xlsx, as a WPF control | high: the chosen sheet (ReoGrid + Grist) | large: upcycle to net10.0-windows, then CSV open/save with a side file | port code (upcycle) | the sheet, beside the CSV/SQL client |
| 13 | Grist (Apache-2.0, TypeScript and Python, 12.2k stars, pushed 9 Dec 2026) | The model behind the sheet: typed columns, one formula per column, linked tables | high: the chosen direction | large: port the model to C#, design the side file | port code (logic ported, not dropped in) | the sheet |
| 14 | BitShelter (MIT, C#, 30 stars, pushed 22 Apr 2024) | "Previous versions" for ordinary files through Volume Shadow Copy; a tray agent and service | high: the owner's local versioning need, A | large: find why it fails on Windows 11, move from .NET 6 to 10 | port code (upcycle) | own engine (versions), shown in Roda |
| 15 | ExcelDataReader (MIT, C#, 4.4k stars, pushed 3 Dec 2026) | Fast read-only .xls and .xlsx, also old .xls | medium: ClosedXML covers .xlsx; this adds old .xls | small: library | port code | CSV/SQL client import |
| 16 | Harlequin (MIT, Python, 6.6k stars, pushed 30 Nov 2026) | Keyboard-first SQL IDE on DuckDB: catalog tree, query history, export | medium: a model for the client's editor | small: read for ideas | ideas only (Python) | Quadrum, CSV/SQL client |
| 17 | DBeaver (Apache-2.0, Java, 52.7k stars, pushed 9 Dec 2026) | The feature yardstick: schema browser, ER diagrams, data compare, import and export | medium: the list to measure against | small to read; large to match | ideas only (Java) | Quadrum, CSV/SQL client |
| 18 | VisiData (GPL-3.0, Python, 9.5k stars) | A column's frequency table in one key; everything from the keyboard | medium: column profile is on the client's list | small: ideas | ideas only | Quadrum, CSV/SQL client |
| 19 | Kiri (Apache-2.0, Rust, 17k stars, pushed 7 Dec 2026) | A container runtime that speaks the Docker Engine API; free for work use | medium: containers are planned (3r); Docker Desktop is paid for larger firms | small: one more program for the 1953B reader | engine only (Rust, own process) | Quadrum, Machines menu |
| 20 | Leapp (MPL-2.0, TypeScript, 1.8k stars, pushed 27 Nov 2026) | Short-lived cloud tokens, rotation, single sign-on sessions, a CLI that asks the store | medium: Spoke-Ego (3z); could hold Databricks and Snowflake sign-ins | small: ideas | ideas only (MPL files could live in Spoke-Ego) | Spoke-Ego |
| 21 | Flectar Mail (AGPL-3.0, Rust, 3.7k stars, pushed 9 Dec 2026) | Mail, calendar, contacts and files as tabs; Work / Personal profiles with a colour per account; CalDAV and CardDAV | medium: 3y's calendars and sign-ins | small: ideas | ideas only | Negotium, the clock's calendar |
| 22 | PI-Desktop (LGPL-3.0, TypeScript, 8.5k stars, pushed 9 Dec 2026) | Project, then session, then agent; Goal mode; Allow / Ask / Deny per tool; session import | medium: the Code room (2530A) | small: ideas | ideas only | Struo, Code room |
| 23 | EnvKit (licence not found; stack not found) | A tray dashboard of local services, one-click `name.test` with a trusted certificate, a log viewer | medium: the Code room | small: ideas | ideas only | Struo, Code room |
| 24 | AlphaVSS (Apache-2.0, C#, 214 stars, pushed 13 Feb 2024) | Volume Shadow Copy from C#: the core under BitShelter | medium: needed for BitShelter (14), little on its own | medium: library, may need its own upcycle | port code | versions engine |
| 25 | NPOI (Apache-2.0, C#, 6.2k stars, pushed 9 Dec 2026) | Read and write .xls and .xlsx, also Word | medium: overlaps ClosedXML | medium | port code | the sheet |
| 26 | Azure Data Studio (MIT, TypeScript, archived, last push 28 Feb 2026) | Notebooks, query-plan view, dashboards; code free to take | medium: query plans for MSSQL | medium: read and port a part | port code (ideas and logic) | Quadrum, CSV/SQL client |
| 27 | libcaesium (Apache-2.0, Rust with a C interface, 211 stars, pushed 16 Sep 2026) | Smaller screenshots without visible loss; PNG and JPG shrunk, WebP | medium: the owner grabs all the time (3d) | medium: call the C interface from C#, ship the DLL | port code (binding) | screen grabber (Spoke-Fanum) |
| 28 | restic (BSD-2-Clause, Go, 37.8k stars, pushed 8 Dec 2026) | Snapshot backups with dedup, run as `restic.exe` | medium: backups beside BitShelter's versions | medium: start it and read its JSON | engine (permissive, but Go) | versions engine |
| 29 | Kopia (Apache-2.0, Go, 15.1k stars, pushed 8 Dec 2026) | Snapshots with dedup, compression, encryption; a GUI to learn from | medium: as restic | medium | engine | versions engine |
| 30 | PowerToys (MIT, 142k stars, pushed 9 Dec 2026): FancyZones, Text Extractor | Window zones (904); text recognition on a grab (`PowerOCR`) | medium: zones already in Later (904, 905); text recognition is a gap below | medium | port code | the shell; screen grabber |
| 31 | SQL Notebook (MIT, C#, 654 stars, pushed 8 Mar 2026) | Notebook-style SQL pages; importers for CSV, Excel and databases; a C# UI to take apart | medium: same language, but built on SQLite where Roda goes DuckDB | large: upcycle, swap the engine | port code (upcycle) | Quadrum, CSV/SQL client |
| 32 | IronCalc (Apache-2.0, Rust, 4.3k stars, pushed 9 Dec 2026) | An Excel formula engine with xlsx, if ReoGrid's own formulas fall short | medium: a fallback for formulas | large: C binding or engine process | port code through a binding, or engine | the sheet |
| 33 | Duplicati (MIT by its LICENSE file, C#, 15.3k stars, pushed 9 Dec 2026) | Versioned, encrypted backups to other drives and clouds, in C# | medium: the backup half of the versions need | large: port parts of the engine | port code (GitHub shows "NOASSERTION"; the LICENSE file says MIT) | versions engine |
| 34 | FreeRDP (Apache-2.0, C, 14.1k stars, pushed 9 Dec 2026) | Roda's own remote desktop client and the shadow server | medium: already planned (1950A, 2567A, 2575D) | already planned | port code | Quadrum |
| 35 | LibreHardwareMonitor (MPL-2.0, C#, 9.6k stars, pushed 9 Dec 2026) | Real CPU temperature and fan readings | medium: already planned (1967B, Spoke-Sincere) | already planned | engine only | Sincere |
| 36 | Open XML SDK (MIT, C#, pushed 16 Nov 2026) | Low-level Office file parts | low: ClosedXML sits on it | small | port code | the sheet |
| 37 | Dapper (Apache-2.0 by its License.txt; C#, 18.4k stars) | Maps query rows to C# objects | low: a SQL client works with free-form result sets | small | port code | CSV/SQL client |
| 38 | Antares SQL (MIT, Vue, 2.7k stars) and Sqlectron (MIT, TypeScript, 4.8k stars, pushed 22 Jun 2026) | Small SQL client layouts | low: DBeaver and Harlequin cover the ideas | small: ideas | ideas only | CSV/SQL client |
| 39 | WSABuilds (AGPL-3.0, Python, 19.3k stars, pushed 15 Sep 2026) | Community builds of Windows Subsystem for Android | low: its README reports crashes on newer Windows 11; Microsoft's closed WSA inside, never fetched by Roda (ROADMAP section 4, "Android through Waydroid in WSL") | small to list it | engine only | Quadrum |
| 40 | Luckysheet (MIT, archived) and x-spreadsheet (MIT, last push 7 Aug 2024) | Small web sheets | low: Univer is Luckysheet's successor | small | port code | the sheet |
| 41 | ShareX (GPL-3.0, C#, 42k stars) | Region and window recording, text recognition, upload targets | low: recording already in Later (section 4) | small: ideas | ideas only | screen grabber |
| 42 | Joplin (AGPL-3.0-or-later by its LICENSE file, except folders with their own) | Local-first notes and tasks | low: tasks are planned (3y); notes are a gap below | small: ideas | ideas only | Negotium |
| 43 | WinDirStat (GPL-3.0) | A map of what fills a disk | low to medium: the gap below | small: ideas | ideas only | Vigil |
| 44 | Ollama (MIT, Go) | A local model runner with a model list | low: already a profile in the AI room (1975B, 1985C) | small | engine | Struo |
| 45 | LibreOffice Calc, ONLYOFFICE, Gnumeric, HyperFormula, DbGate, HeidiSQL, Beekeeper Studio, DB Browser for SQLite, SQLiteStudio, SmoothCSV | Yardsticks only | low | small: ideas | ideas only | the sheet, CSV/SQL client |
| 46 | WSM (Apache-2.0, C++, 6.3k stars, pushed 6 Dec 2026) | macOS apps as Windows windows from a headless VM | low: not daily work | small to start it from the Machines menu; large to show its windows in Roda | engine only (own process) | Quadrum |
| 47 | Gitea (MIT, Go, 59.6k stars, pushed 9 Dec 2026) | A local git server with a web view | low: GitHub is used today | medium: run as an engine | engine | Struo |
| 48 | nzgo (MIT, Go, 5 stars) and nzpy (Apache-2.0, Python, 11 stars) | Readable Netezza wire protocol, for an open .NET driver of our own | low now: ODBC first; would matter if IBM's driver gets in the way | large: write a driver | port code (logic) | CSV/SQL client |
| 49 | Playnite (MIT, C#, 14.7k stars, pushed 9 Dec 2026) | One game library over all stores, its store plugins in C# | low: not daily work; the Games room (2530A) | large | port code | Otium, Games room |
| 50 | Waydroid (GPL-3.0, Python, 12.7k stars, pushed 15 Nov 2026) | Android apps as windows, in a Linux container | low: Linux only; whether WSL 2 carries Android's binder: not found; to test (ROADMAP section 4, "Android through Waydroid in WSL", 11 Dec 2026) | large | engine only | Quadrum |
| 51 | Bruno (MIT, JavaScript, 48.8k stars) | An API tester whose collections are plain files in git | low: not daily work | large | ideas only (JavaScript) | Struo |
| 52 | Univer (Apache-2.0, TypeScript, 32.6k stars, pushed 9 Dec 2026) | A full Excel-like sheet in a web page, inside Roda's WebView2 | low: the sheet direction is ReoGrid | large | port code | the sheet (fallback) |
| 53 | Everything (voidtools, closed) | Instant name search | low: RodaFind already does it (4c) | - | ideas only | Indago |
| 54 | WSA-Next (wesmar, https://github.com/wesmar/wsa-next; MIT for its own code, read 11 Dec 2026) | Android 15 built from AOSP on Microsoft's WSA 2407 Windows host: apps as Windows windows, Start menu entries, notifications as Windows toasts, .apk files by double-click, Google Play in the main release (a variant without Google's apps can be built), Windows Hello as the fingerprint sensor, Bluetooth, a 6.18 kernel; an installer with a full command line (`status`, `apps`, `install-apk`, `launch`, `stop`) | high as an engine Roda uses when the person has installed it: the fullest Android on Windows today. Its own code is MIT, but it runs Microsoft's closed WSA host and vendor image, keeps Microsoft's package identity, and its Google Play release carries Google's apps; part of its Android side (`vendor/wsa`) is not published | large | engine, used if present; its MIT installer and host code (C++) to read | Android, ROADMAP section 4 "WSA-Next, used if present" |
| 55 | Uncorked (grubwire/Uncorked) | not found: GitHub answers 404 for the repo | low | - | not found | - |
| 56 | Soft Serve (MIT, Go, 7.3k stars) | A small command-line git server | low: archived on GitHub since the INSPIRATION entry (checked 9 Dec 2026) | - | engine | Struo |
| 57 | AmviBackUp, FileHistoryClone | Versioned copies as plain files | low: not looked at; FileHistoryClone's licence not found | - | not found | versions engine |
| 58 | WineDroid (GPL-3.0-only, Rust, 545 stars, pushed 10 Dec 2026; added 10 Dec) | Android APKs run without booting Android; no VM, no image | low for now: very early, no Windows build; its WebAssembly build could run in the shared web engine | large | engine only | Quadrum |
| 59 | AOSP SystemUI and Launcher3 (Apache-2.0 for most files, Java and Kotlin; added 10 Dec) | Android's quick-settings tiles, notification shade and app drawer, taken from the code | medium: both panels are "android-adjacent" (the owner); licence headers not checked file by file | large | port code (model and rules; the look as ideas) | the status panel, the program panel |
| 60 | Redroid (Apache-2.0 to check; added 11 Dec 2026) | Android in a Docker container, made for servers; seen through a mirroring viewer such as scrcpy | low: no separate app windows; a container route for Quadrum | large | port code or engine | Quadrum, Android |
| 61 | Anbox (GPL-3.0 to check; added 11 Dec 2026) | Waydroid's predecessor: Android in a container on Linux | none: discontinued in 2023 | - | - | - |
| 62 | Android Translation Layer, "ATL" (GPL-3.0 to check; added 11 Dec 2026) | Android apps run on Linux without Android, as Wine does for Windows programs; used by postmarketOS | low for now, medium on a free Roda (section 5, Route A): the same idea as WineDroid, very early | large | engine only | Android, free system |
| 63 | BlissOS and Android-x86 (open source; AOSP's Apache-2.0 with GPL parts, to check; added 11 Dec 2026) | Android built for PCs, which boots in a virtual machine | medium: a QEMU machine in the Machines menu today, with no new engine; a whole Android screen, not app windows | medium | engine only (QEMU and the image stay outside Roda) | Machines menu, Android |
| 64 | Android Emulator (Google, from Android Studio; the emulator's code is open, the system images with Google Play are under Google's licence; added 11 Dec 2026) | Google's own emulator, with Play images | low: heavy, made for developers; its Play images cannot ship with Roda | - | own licence | - |
| 65 | Genymotion (commercial; added 11 Dec 2026) | An Android emulator for testing | none: commercial | - | own licence | - |
| 66 | scrcpy (Apache-2.0 to check; added 11 Dec 2026) | Shows a real Android phone on the desktop and controls it with mouse and keyboard; newer versions can show one app (to check) | medium: the only route that is truly "as on the phone" (the user's own apps, store, sign-ins and notifications; device-checking apps run, but many show black when mirrored and some refuse while developer options are on), at the price of turning on debugging on the phone | medium | port code or engine (a separate program) | Android, ROADMAP section 4 "Your phone's apps in Roda" |
| 67 | AdvancedSharpAdbClient (Apache-2.0 to check, C#, a NuGet package; added 11 Dec 2026) | adb, Android's debugging channel, from C#: install and start apps, list them, forward ports | medium: every Android route but WineDroid talks adb (a phone through scrcpy, WSA, BlissOS in QEMU, Waydroid) | small | port code (NuGet) | Android |
| 68 | microG (Apache-2.0 to check; added 11 Dec 2026) | An open stand-in for Google's Play services: sign-in, push notifications, maps | medium: what lets more phone apps run without Google's own services (ROADMAP 3ad, "As on the phone") | large | engine only (inside WineDroid or an Android image, never in Roda) | WineDroid, Android |

Corrections to `INSPIRATION.md` found on the way (not changed there yet):
- Duplicati: its LICENSE file says MIT (GitHub shows "NOASSERTION"), so its C# code can be
  ported with its notice.
- Dapper: its License.txt says Apache-2.0. CsvHelper: dual MS-PL and Apache-2.0.
- Joplin: AGPL-3.0-or-later, except folders with their own LICENSE file. Ideas only.
- Soft Serve is now archived on GitHub.
- Uncorked: the repo `grubwire/Uncorked` does not exist on GitHub (404).
- The screen grabber's Spoke is Fanum now (2541); INSPIRATION.md still says Percipio.

### Useful code for Android (11 Dec 2026)

The owner: "Which ones of these contains useful code for us", then "yes, add it". Roda is C# under Apache-2.0, so it takes
code only under permissive licences; GPL code goes only into an engine of its own, such as WineDroid (GPL-3.0-only).
Judged from each project's purpose and licence; nobody has read the code yet, and the licences are to check.

- **For Roda:** scrcpy (row 66: its phone-side server used as it is, and a C# client of Roda's own that shows the
  phone's video in a Roda window and sends mouse and keys back, the same job as Roda's planned VNC window; or scrcpy
  started as a program), AdvancedSharpAdbClient (row 67: adb from C#, for every route that uses adb), and AOSP
  (row 59: the reference for notifications and the app drawer "as on the phone").
- **For WineDroid:** the Android Translation Layer (row 62: the same problem solved on Linux; its versions of Android's
  interfaces and its list of working apps, to compare with WineDroid's insides) and microG (row 68: Google's services,
  openly).
- **To read, MIT:** WSA-Next (row 54): its installer and background host (C++) solve install, update by manifest,
  .apk files from Windows, and app windows, toasts and Start menu entries on Windows, which Roda's Android room also
  needs. Its Android images and the WSA host it runs on are not MIT and are not for Roda to ship.
- **Settings to copy, no code:** BlissOS and Android-x86 (row 63: the QEMU settings they recommend), Waydroid (row 50:
  how it shows each app as a window, if the WSL route is tested).
- **Nothing useful:** Redroid, Anbox, Google's Android Emulator, Genymotion, WSABuilds.

### WSA-Next's updater and APK reader, read (11 Dec 2026)

The owner: "At least it sounded like we could use a lot of the good bits", then "yes, read the updater and apk reader".
Read from wesmar/wsa-next at commit `fad5007` (11 Dec 2026). Its own code is MIT ("WSA-Next © 2026 Marek Wesołowski -
wesmar"), so Roda may port it to C# with that notice in the file and in `THIRD-PARTY-NOTICES.md`. It is C++23 on
WinHTTP and Win32; nothing is copied as it is.

**The updater** (`src/net/Downloader.cpp`, `src/core/Manifest.h`, `Install.cpp`, `src/install/Unpack.*`), next to
Roda's `ReleaseFetch.DownloadCheckedAsync` (one file of a GitHub release, checked against SHA256SUMS and GitHub's
fingerprint, written to `.part`, then moved into place; a failure deleted the `.part`). The first three rows were
**ported 11 Dec 2026** as `src/Roda.Common/Updates/DownloadRules.cs` and the download in `ReleaseFetch.cs`:

| WSA-Next does | Roda today | Worth taking |
|---|---|---|
| Resumes a broken download: the `.part` is kept, its bytes hashed again, and the rest asked for with an HTTP `Range` (200 means start over, 416 means done) | Starts over; the `.part` is deleted | **Ported.** Small, and MSJW: a dropped Wi-Fi costs nothing. A `.part` whose digest fails is still deleted |
| Up to N attempts with a growing pause; an attempt during which the network changed is not counted, and it waits for a network to come back (Windows' network notifications, nothing polls) | One attempt | **Ported**, with .NET's `NetworkChange` events: 5 counted tries, a 60-second stall counts as a break |
| Refuses a body bigger than the size the release lists, while it downloads | Checks only after | **Ported** |
| HTTPS only; no redirect from HTTPS to HTTP; after a network error, tries HTTP/1.1, since some proxies break HTTP/2 | HttpClient's defaults | HTTPS only: **ported**; the HTTP/2 fallback only if it is ever seen |
| A release manifest: many parts, each with its packed and unpacked SHA-256; only the parts whose digest changed are downloaded | One file per part (a zip) | **Later**, if a part grows large (Android images, a WineDroid prefix) |
| Every part unpacked to `<name>.new`; only when all are complete are they renamed into place, so a failure leaves the old release running. The rename itself goes file by file | `PartState` already unpacks into a `.new-` folder before moving | Roda has the idea; nothing to add for single-zip parts |
| The previous release kept on the server; "Roll back" installs it on request; an older release is never taken as an update | Not there | **Built 11 Dec 2026** for Roda's own update: "Go back to 0.4.x" on the Updates page, after a check; the version updated from when Roda recorded it, else the newest older release |
| A catalog signed by the publisher vouches for the manifest; Authenticode checked with WinVerifyTrust, the root keys pinned | SHA256SUMS, GitHub's fingerprint, and the package's signature (`PartSignature`, WinVerifyTrust) | Roda's checks already cover it |

**The APK reader** (`src/apk/Zip.*`, `AppManifest.*`, `Bundle.*`, about 750 lines; **ported 11 Dec 2026** as
`src/Roda.Machines/ApkFile.cs`, used when an app is added): reads an app file on Windows with
no Android and no WineDroid. Roda today asks WineDroid (`WineDroid.Inspect`), so before WineDroid is fetched, or
with one too old to inspect, Roda cannot name the app it is about to add.

| WSA-Next does | Worth taking |
|---|---|
| ZIP central directory, ZIP64 included, stored and deflated entries (with Mark Adler's `puff`, zlib licence) | Not needed: .NET's `ZipArchive` does this |
| Android's binary XML (`AndroidManifest.xml`): package, split name, versionName, versionCode (with versionCodeMajor above 32 bits), the app's label | **Yes**: a C# port, bounds-checked as the original is |
| The label from `resources.arsc` when the manifest names a string resource: the default configuration, else English, else the first | **Yes**, with the same order; Norwegian first when there is one would be Roda's own addition |
| Recognises a plain APK, `.apks` and `.apkm` (split APKs) and `.xapk` (splits and OBB game data) by their content; picks the base APK, the splits of the same app and only the best ABI's native split | **Yes** for recognising and naming them; installing splits needs WineDroid to take them, a WineDroid question |
| Compares versions before installing: newer offers Update, the same Reinstall, older only a warning (Android refuses to go back) | **Yes**: the rule for Roda's "Add … to Roda?" dialog (2652B) |
| No signer and no icon | Roda keeps asking WineDroid for those (2667A, 2659A) |

Not read yet: its Start menu handling of Android apps (`src/apk/AppsInWindows.cpp`) and its transfer of an APK into a
running Android (`Transfer.cpp`); the second is WSA-specific.

## Feature gaps

Things these projects do that Roda neither has nor plans in `ROADMAP.md`.

First, four needs that are written in `INSPIRATION.md` but have no section in `ROADMAP.md`
yet: the CSV/SQL client, the spreadsheet (ReoGrid + Grist), local file versions (BitShelter),
and the info room on an old phone (PhoneBox). Each needs its own roadmap section when it is
planned. The info room has one since 17 Dec 2026 (ROADMAP 3ba: Roda feeds PhoneBox's own agent, which also covers G15). The gaps below are beyond those four.

| # | Gap | Shown by | Where it would fit | Rough effort |
|---|---|---|---|---|
| G1 | Text recognition on a grab: crop an area, get its text on the clipboard (Windows' own `Windows.Media.Ocr`) | PowerToys Text Extractor (MIT), ShareX (idea) | screen grabber, a fourth choice in the camera menu | medium |
| G2 | Smaller screenshot files and WebP as a save type (924 has JPG and PNG only) | libcaesium (Apache-2.0) | screen grabber, Save As | medium |
| G3 | A notebook view for SQL: text, queries and results kept together in one file | SQL Notebook, Azure Data Studio | CSV/SQL client | large |
| G4 | Query plans for MSSQL, Snowflake and Databricks, shown as a tree | Azure Data Studio, DBeaver | CSV/SQL client | large |
| G5 | ER diagram of a schema | DBeaver | CSV/SQL client | large |
| G6 | Connections held by Spoke-Ego instead of by the client: Databricks and Snowflake tokens short-lived, the long-lived one in the store | Leapp | CSV/SQL client with Spoke-Ego (3z); INSPIRATION.md says Credential Manager today | medium |
| G7 | A map of what fills a disk, opened from the low-disk alert (1769) | WinDirStat (idea); SpaceSharp (MIT) and Roomy (MIT) inspected 13 Dec 2026 and skipped under "Keep what we have first" | Vigil stays read-only (2510B) and hands off from 1769: existing `gdu` / `Spoke-Generalmajor` disk map to see what fills the drive, **PEroxide** (`--live`, external GPL-3.0 BleachBit engine from Ianitor) to clean junk, and `czkawka_cli` (MIT external engine) under **Spoke-Indago** for deduplication | small |
| G8 | Words inside documents in the search, not only names (RodaFind indexes names, sizes and dates, 833A) | Everything (idea), INSPIRATION's Indago list | Indago | large |
| G9 | Contacts over CardDAV, beside 3y's CalDAV calendars | Flectar Mail | the clock's calendar, Negotium | medium on top of 3y |
| G10 | Work / Personal profiles that group accounts, each with a colour | Flectar Mail | Spoke-Ego's page (3z) | small on top of 3z |
| G11 | A mail client | Flectar Mail (idea) | Negotium, as an engine or a program on a list | large |
| G12 | Local notes, kept as plain files | Joplin (idea) | Negotium, or the status panel beside the task list (3y) | medium |
| G13 | Local https names for projects (`name.test`) with a locally trusted certificate, and a dashboard of local services with port-conflict checks | EnvKit, Kiri (`name.kiri.local`) | Struo, Code room | large |
| G14 | Code room sessions kept, searched and archived; a Goal mode with acceptance criteria; sessions imported from Claude Code | PI-Desktop (idea) | Struo, Code room (3n's AI room as it becomes Code) | large |
| G15 | Events out of Roda: webhooks and MQTT, so a phone, Home Assistant or a script can react to an alert or a waiting AI session | PhoneBox | the developer channel (2539A), read-only first | medium |
| G16 | A local git server | Gitea | Struo | medium (as an engine) |
| G17 | macOS and Android apps as windows on the Windows desktop | WSM, Waydroid, WSABuilds, WineDroid; added 11 Dec 2026: ATL, BlissOS in QEMU, Redroid, scrcpy (the phone itself) | Quadrum, as outside engines | large |
| G18 | Single-node Kubernetes and public share links for a container | Kiri | Quadrum, containers (3r says compose and images are not in its step) | large |
| G19 | One game library over all stores | Playnite | Otium, Games room (named in 2530A, no plan) | large |
| G20 | A model manager for local AI models (list, pull, remove) | Ollama | Struo, AI room | small |
| G21 | An API tester whose collections are files in git | Bruno | Struo | large |

Already planned, where a project matches a planned item:
- FreeRDP: Roda's own remote desktop client (1950A), gateways (2567A), the shadow server
  probe (2575D), section 3l and 3aa.
- LibreHardwareMonitor: the hardware room and the real CPU temperature (1967B, 1770),
  section 3m, Spoke-Sincere in section 5.
- PowerToys FancyZones and Workspaces: window grid and saved layouts (904, 905), section 4.
- ShareX's recording: screen and sound recording, section 4.
- Clipboard history that survives a reboot: 1643A, section 3g.
- Virtual desktops with their own wallpaper: 494 (section 4) and 1852A (section 3k).
- Containers (Kiri's window as the yardstick): section 3r.
- Matrix and XMPP for one inbox: the SoMe room's Matrix bridges, section 4.
- Ollama: a profile in the AI room, 1975B and 1985C, section 3n.
- Leapp's short-lived tokens and PI-Desktop's Allow / Ask / Deny: Spoke-Ego's grants and
  "use without handing over", section 3z.
- Everything-style name search: RodaFind, 4c, section 1.
- Flectar's CalDAV calendars and provider sign-in: section 3y.
- QEMU and Proxmox consoles: section 4 and 3aa (2579A, 2580B).

## Open for when the CSV/SQL client is planned

Answered 16 Dec 2026 (ROADMAP section 3az): connections' secrets are Spoke-Ego's (3z), held in Windows' credential
storage until Ego exists; the client is a Spoke of its own, Spoke-Quaero (3320C, 3321A), and Oracle goes through ODBC
(3329A). The questions as they stood:
- Where the client's connections live: in Windows' Credential Manager as INSPIRATION.md says,
  or in Spoke-Ego (G6).
- Which Spoke carries it: Quadrum (as filed) or a Spoke of its own. A Spoke has one licence
  (section 5), and Oracle's driver is under Oracle's own licence.
