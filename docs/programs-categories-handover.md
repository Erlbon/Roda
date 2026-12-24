# Programs menu: slow first open and automatic categories (handover, 8 Dec 2026)

For whoever continues this on another machine or in a fresh session. **Research only so far: no code is changed.**
Branch `claude/programs-categories-main` (cut from `main`). This file is the only change on it.

The owner's words (7 Dec 2026): "the programs took a long time to open first. Do we really have no way to automatically
categorise programs? check their categories in choco/winget/pinget or something?"

## Where it stands

1. Research is done (both parts below). The numbers are from a test PC, installed Roda 0.4.610.
2. The owner's answers, 8 Dec 2026 (in chat):
   - No ideas of his own: "build the decision page".
   - winget has no classification. Checked: its newest manifest schema (v1.28) has only free-form Tags and a Moniker.
   - So programs get a hierarchy that **slots into the Dewey Decimal Classification**: every program gets a real DDC
     number and the tree "reasonably follows some of the (highly questionable DDC) logic". Not a look-alike tree of
     our own (that was option A, not taken).
   - DDC has no ready list of program kinds; 005 and 006 are subjects for books about computing. The numbers are
     checked against OCLC's DDC 23 summaries (three digits) and LibraryThing's Melvil pages (decimals).
   - Copyright: OCLC owns the current DDC wording; the 12th edition (1927) is public domain in the US. Roda's menu uses
     its own names on the numbers. OCLC claims "Dewey", "DDC" and "Dewey Decimal Classification" as trademarks, so
     none of them is used in Roda's menus.
   - He proposed a name for the scheme, BSC or BSDC. Neither is in the Library of Congress register of
     classification-scheme codes (nearest: "bsbddc"). Not asked; parked with the Dewey numbers.
   - **Later the same day the Dewey numbers were parked** (the owner: "fuck the dewey numbers right now after that
     debacle"; I had claimed, unchecked, that Dewey had numbers for kinds of software). Parked, not dropped.
3. **Decided in chat, 8 Dec 2026: the class list is freedesktop's categories as they are** (Desktop Menu
   Specification 1.1, appendix A: the main categories become the menu's columns, the additional categories its
   groups). The owner: "Good standards are made to follow". Rescue and repair tools go under System ("Rescue is
   obviously system. That is what you are repairing"). Reading rules, not changes to the list: toolkit categories
   (GTK, Qt, KDE, GNOME...) are ignored; a program with several main categories is shown once, under its first.
4. Proposed, not decided: the sources are layers, not alternatives; a program gets the first sure answer from
   (1) Windows' own registrations (`HKLM\SOFTWARE\Clients\StartMenuInternet`, `Clients\Mail`, `Clients\Media`) and
   the file types it registers (`RegisteredApplications`, `Capabilities\FileAssociations`), plus the Start Menu
   folder and its exe's FileDescription; (2) a table built once and shipped in Roda, from Flathub/Debian categories,
   Wikidata (CC0), winget-pkgs and Chocolatey tags, mapped to freedesktop names; (3) a classification text per
   category (keywords, file types, examples) matched against the program's own text; (4) only if the owner allows the
   network: Store categories or the AI.
5. **Answered 8 Dec 2026** on the decision page `roda-programs-decisions\index.html` (all as
   recommended; the layers in point 4 are therefore decided too):
   - 2370C: one shared program list read once in the background at start, icons fetched right after it at low
     priority, and the menu built hidden at start, so the first open is instant. No icon cache on disk.
   - 2371A: the list is read again only when something changes: watch both Start Menu folders and Windows' install
     and uninstall messages for Store apps.
   - 2372A: all three offline layers now (Windows' registrations and file types; Roda's own table; a classification
     text per category matched against the program's own words).
   - 2373B: Roda's table is generated once from open data (Flathub and Debian categories, Wikidata, winget and
     Chocolatey tags, mapped to freedesktop names), checked by hand, plus hand lines for Windows-only programs.
   - 2374A: no network to place a program. What nothing places goes under "Uncategorized".
   - 2375B: main categories stacked in a few columns under their amber headings, columns filled evenly, within the
     768-pixel rule. Only categories that have programs are shown. (the owner admired this mockup.)
   - 2376C: finer categories become grey group headings only when a main category has more than eight programs.
   - 2377A: category names in plain words, translated like the rest of Roda. **Condition: the owner goes over the whole
     Norwegian list (freedesktop name, English word, proposed Norwegian) before any Norwegian name is written.**
   - 2378B: a newly installed program goes straight into its category with a small blue dot until first opened;
     only programs nothing could place go into "New".
   - 2379A: "Uncategorized" stays, at the end.
   - 2380B: shortcuts that are not programs (Uninstall, Help, readme, website links) are hidden from the menu; search
     still finds them.
   - 2381C: lines for the owner's own programs in Roda's table, and Roda also reads a .desktop-style file next to an
     exe (`Categories=...`), so any program can state its own category.
   - 2382C: the existing menu is re-sorted once when the update arrives, except programs in a group the owner named
     himself (any group that is not one of the old seven); from then on every hand move is recorded and never undone.
   - Also 8 Dec: every category has a DDC number (`docs/programs-categories/freedesktop-ddc.md`; 005.5 for Office
     and the default). **Where freedesktop and DDC disagree, freedesktop decides** (the owner: "everything inside 005.5
     is made by people that don't work with programming for a living. freedesktop is").
   - Next: build it (branch from main; build x64 and RodaPE and run all tests before any code commit).
6. **Built 8 Dec 2026** on branch `claude/programs-menu-build-4ed81d` (2370C-2382C), tried in a running Roda on the
   laptop:
   - One shared list (`AppGrabberService.StartInstalledRead`), read once at start on a thread of its own, then again
     only when a Start Menu folder or the Store-app registrations change. At start: about 1.6 s for both Start Menu
     folders and 2.9 s for the Store apps (Debug build); before, the Store apps were read three times at every start.
     A below-normal thread priority made the Start Menu read 5 to 10 times slower inside Roda, so the thread runs
     at normal priority.
   - The layers (`ProgramClassifier`): own `.desktop` file, Windows' registrations and file types, the Start Menu
     folder, Roda's table, the words of each category. Data in `src/Roda.AppGrabber/Categories/` (categories.tsv
     with every DDC number; programs.tsv by hand; programs-generated.tsv from Wikidata and Flathub, see
     programs-sources.md; the generator is in `docs/programs-categories/generate-table/`). On the laptop: 218
     programs sorted in 0.3 s, 33 left unplaced.
   - StrategyGame was missing from the games row of freedesktop-ddc.md; added with the other games' 794.8.
   - Norwegian category names are not written yet (2377A's condition).
7. **Edit mode, answered 8 Dec 2026** (all as recommended, on `roda-programs-edit\index.html`).
   Settled before the page, in his words: one Edit toggle in the menu, then one click on a blue tick per program to
   show or hide it, no right-click needed; dragging between categories and picking a finer category are wanted.
   RodaPE gets the toggle but no uninstalling (WinPE has no uninstaller list).
   - 2383A: in edit mode a hidden program stays where it was, greyed, with an empty tick; one click brings it back.
     Outside edit mode it is gone.
   - 2384B: hidden means gone from the category columns and from All programs; search still finds it (as helpers).
   - 2385A: main and finer headings get a tick too; unticking one hides everything under it, and programs installed
     into it later stay hidden.
   - 2386C: Uninstall runs the program's own uninstaller from Windows' list (Store apps removed for the user's own
     account) after one question naming the program and its maker; where Roda finds no uninstall entry it opens
     Windows' "Installed apps" page. An entry that belongs to a larger package (Skype for Business inside Office)
     is said so, and Roda offers to hide it instead. No network.
   - 2387B: in edit mode a bin on each row marks it for removal (struck through); one button "Uninstall N
     programs..." asks once with the list and runs the uninstallers one after the other (Store apps and Windows
     installer packages quietly, the others with their own windows).
   - 2388A: Roda ships an offline list of programs people usually remove (Win11Debloat's app list, MIT by its
     project, notice kept; read the list and its licence file before copying; plus hand lines for retired programs
     such as Skype). In edit mode a match gets a small "often removed" tag; nothing happens unless he clicks.
   - 2389A: dragging only in edit mode; a drop on a grey finer heading sets the finer category too; every drag is a
     hand move (2382C). Right-click "Change category" gets the finer categories as a submenu under each main one.
   - Next: build it on a new branch from `claude/programs-menu-build-4ed81d` (PR #24), or from main once #24 is merged.
   - **Built 8 Dec 2026** on branch `claude/programs-edit-mode` (cut from `claude/programs-menu-build-4ed81d`):
     the Edit toggle at the right of the menu's top row; ticks on programs, main and finer headings; hidden state
     saved in AppConfig.xml (`Hidden` on a program or a group, `HiddenSub` on a group for its hidden finer
     categories); All programs leaves hidden programs out, search keeps them. The bin and "Uninstall N programs..."
     (`ProgramUninstaller`, `UninstallFinder`; desktop build only); the "often removed" tag from
     `Categories/often-removed.tsv` (Win11Debloat's `Config/Apps.json`, which replaced its `Appslist.txt`; MIT notice
     kept; see programs-sources.md). Dragging in edit mode onto a main heading, a group or a grey finer heading;
     "Change category" lists every main category with its finer ones as a submenu. Edit mode ends when the menu
     closes (except for its own questions). The lists keep A to Z order when hidden programs are left out, and the All
     programs column sits at the top of its column (it was centred when the other columns were taller).
     Tried live on the laptop: the toggle, ticks, hiding a program (greyed in place) and a main heading, hidden ones
     gone from the columns and All programs outside edit mode while search still finds them, the bin marking a
     program (struck through, "Uninstall 1 program..." shown), the "Part of a larger package" question on Skype for
     Business (cancelled; edit mode kept), and "Change category" listing the main categories as submenus.
     Not tried live (the desktop was shared with another session's VM work): the "Uninstall N programs..."
     question itself, dragging, a finer heading's tick, and the finer submenus' contents. No program was uninstalled.
8. **Norwegian category names (2377A), done 8 Dec 2026** on branch `claude/programs-categories-nb`. The owner went over
   the whole table (code, English, proposed Norwegian) in chat. He changed 15 rows and kept the rest as proposed ("just
   put it in. No glaring mistakes, at least"). His words, as he wrote them:
   AudioVideo Lyd og Bilde, Education Utdannelse, Building Programmeringsverktøy, IDE Programmeringsklienter, Profiling
   Profileringsverktøy, WebDevelopment Nettutvikling, PDA Mobile enheter, WordProcessor Tekstbehandling,
   RasterGraphics Billed- og Fotoredigering, Dialup Modem, Feed Strømming og podcaster, Languages Språk,
   DataVisualization Datavisualisering, ParallelComputing Paralellprosessering, GUIDesigner Grafisk designer.
   - The names are in texts.json "nb_NO", keyed by the English in categories.tsv. Nine were there already with the same
     word (Lyd, Spill, Bilder, Innstillinger, System, E-post, Meldinger, Sikkerhet, Tilgjengelighet).
   - "Sleep" (already "Hvilemodus") and "History" (already "Logg") have their own keys, "Programs menu category: Sleep"
     = Søvn and "Programs menu category: History" = Historie. `FreedesktopCategories.DisplayName` tries that key first
     (`AutoTranslate.Exact`), then the English.
   - `LanguageTests.Every_programs_menu_category_has_Norwegian` fails when a category in categories.tsv has no
     Norwegian: a new or renamed category needs its Norwegian in the same change.
   - Asked after the build: the capitals in "Lyd og Bilde" and "Billed- og Fotoredigering", and the spelling
     "Paralellprosessering". He chose A (8 Dec 2026): lowercase inside a name, like the rest of Roda's Norwegian, and
     the dictionary spelling. Written as "Lyd og bilde", "Billed- og fotoredigering", "Parallellprosessering".

## 1. Why the first open is slow

From the code and `%LOCALAPPDATA%\Roda\Logs\12-07-2026.log` on the test PC:

- **Each read of the installed programs costs 1.1 to 1.5 s**: user Start Menu 170-270 ms, all-users Start Menu
  230-390 ms, Store apps 360-710 ms (logged by `AppGrabberService.GetAppsUnlocked`).
- **It is read again and again, and nothing is kept.** Three callers each read it themselves:
  `ProgramsMenu.RefreshInstalled` (`src/Roda.MenuBar/ProgramsMenu.xaml.cs`), the search box's `StaReader`
  (`src/Roda.Search.Shell/FileSearchBox.xaml.cs`) and `ProgramsMenuFillService` (`src/Roda/Services/`). The
  `_readLock` makes them take turns, so later callers wait. At start it ran twice in a row; one menu open at 19:28:24
  read it three times back to back (about 2.5 s).
- **The menu is built only on its first open.** `UserControl_Loaded` runs when the popup first opens: it builds every
  group, then starts the read. The "All programs" column appears only after the read (1.5 s or more), so the menu is
  rebuilt and grows while it is open.
- **Icons load one at a time, on first sight.** `ApplicationInfo.Icon` queues each icon on ManagedShell's single
  `IconHelper.IconScheduler` thread. Measured: SHGetFileInfo on all 154 Start Menu shortcuts took 2.7 s cold, 1.6 s
  warm.
- Not measured inside Roda itself (the roda MCP server did not connect then). The numbers are the log's and the
  stand-alone measurement's.

Fix ideas (not built, to go on the decision page):

- **A. One shared, cached list** in `AppGrabberService`, read once in the background at start (the fill service already
  reads it 5 s after start). The menu, the search box and the "New" check all use it. It is refreshed when the Start
  Menu folders change (FileSystemWatcher on both, plus the package catalog's install and uninstall events for Store
  apps), not on every open.
- **B. Build the menu before it is first opened**: create the popup content hidden at start.
- **C. Fetch the icons ahead of time**: after the list is read, load every item's icon in the background at low
  priority. Optionally an icon cache on disk (one PNG per target path plus a timestamp).
- A alone removes the 1.5-2.5 s wait and the jumping menu. A and C together make the first open instant.

## 2. Automatic categories

**Today:** `ProgramSorter.GroupFor` (`src/Roda.AppGrabber/ProgramSorter.cs`) matches the shortcut's file name against
Cairo's old built-in list (about 75 names, 7 groups). On the first run on the test PC it sorted 14 programs: Accessories 6,
Internet 6, Media 1, Productivity 1. Everything else got no group.

The test PC has 144 Start Menu shortcuts (about 100 real programs once help, uninstall and readme entries are left out) and
12 Store apps. The sources, tried on the test PC:

| Source | Offline? | What it gives | On the test PC |
|---|---|---|---|
| The Start Menu folder the shortcut sits in | yes | Windows' own groups: Administrative Tools, System Tools, Accessibility, Accessories, Windows PowerShell, Windows Kits, Visual Studio | about 45 shortcuts get a sure group for free (Administrative Tools alone has 22) |
| Chocolatey (`C:\ProgramData\chocolatey`) | yes | free-form tags per package in `lib\<pkg>\<pkg>.nuspec` (`browser`, `media player`, `editor`, `disk`, `sql`...) | choco 2.7.5, 65 packages. `.chocolatey\<pkg>.<ver>\.registry` stores each package's InstallLocation and DisplayIcon, so a shortcut's target can be traced to its package: 35 shortcuts (about 17 programs) matched. The tags need a small tag-to-group table |
| Windows Uninstall registry entries | yes | name, publisher, install folder; **no category** | 102 of 144 shortcuts matched to an entry. Useful only as a key into a table |
| winget | needs the network | manifests have Tags and a Moniker, **no category field** | **not installed on this LTSC PC** (LTSC IoT has no App Installer). Its index (source.msix, a few MB) would have to be downloaded |
| Scoop | yes, if installed | the bucket name only (main, extras, games...): very rough | not installed on the test PC |
| Microsoft Store category | needs the network | a real category per Store product, from the Store's catalog service | 12 Store apps (Claude, WhatsApp, Terminal, WinDbg, Unity Hub, NVIDIA, Realtek...). Nothing on disk: the AppxManifest has no category |
| freedesktop / Flathub categories | offline if copied in | the standard Linux categories (AudioVideo, Development, Graphics, Network, Office, System, Utility, Game) | covers the cross-platform apps (Firefox, VLC, Blender, Sigil, Git, Python, Opera, Chrome). Could be copied once into Roda's built-in table, license noted; no network at run time |
| A bigger built-in table of well-known apps | yes | whatever we write | the best cover for common apps |
| Nothing | - | - | The owner's own apps (Dossier, PhotoCraft, WordCraft, PdfCraft, GridCraft, ArtCraft, JustManager, uniTerm, VMCreate) are in no catalog. They could carry their own category (a file next to the exe, or a shortcut property), or be sorted once by hand |

Rough cover on the test PC if the folder rules, the Chocolatey tags and a bigger built-in table are combined: about 80 of the
~100 real programs, all offline. Store categories and winget would add only a few more here, and both need the network.

### How the Chocolatey match was done (to redo it on another machine)

1. List every `.lnk` under both Start Menu folders with its target (WScript.Shell `CreateShortcut(path).TargetPath`).
2. For each package in `C:\ProgramData\chocolatey\lib`, read `<tags>` from its `.nuspec`. Its install folders are
   `lib\<pkg>` plus every `InstallLocation`, and the folder of every `DisplayIcon`, from
   `.chocolatey\<pkg>.<version>\.registry` (XML, `<key>` elements).
3. A shortcut belongs to a package when its target lies inside one of those folders.
4. The same test against the Uninstall keys (HKLM, HKLM WOW6432Node, HKCU; `InstallLocation` and the folder of
   `DisplayIcon`) gives the uninstall-entry match.

The scripts are in `docs/programs-categories/` (`targets.ps1`, `match.py`, `folders.py`, `icons.ps1`; the original
findings note is `findings-note.md` there). They read and write a `roda-programs` folder in the temp folder, or the one
given (`targets.ps1 -Out <folder>`, `match.py <folder>\targets.tsv`); run `targets.ps1` first. Their output (`match.txt`, a list of the PC's installed programs) is not in the repo, which is public. Mind the
backslash trap: write such scripts as files, not with inline `python -c` or heredocs.

## Rules that apply

- Ask the owner in plain text, one point at a time; two or more choices go on a decision page, not in chat.
- Nothing that installs, downloads or changes something without showing what (winget's index or the Store catalog
  would be network fetches: ask first).
- Temp files in the `roda-programs` scratch folder, outside the repo. No commits or pushes of code without his go.
- Another session worked on the menu bar's looks (`menubar-look-fixes`, merged as PR #20). Check `ProgramsMenu.xaml`
  for its changes before editing.
