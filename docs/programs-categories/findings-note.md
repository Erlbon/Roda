# Programs menu: slow first open, and automatic categories (research, 7 Dec 2026)

Session: roda-programs-categories (worktree programs-categories-a23e4d, now on branch claude/programs-categories-main from origin/main 9fd11c4). No code changed. Re-checked against main: AppGrabber, ProgramsMenu, ProgramsMenuFillService are unchanged; FileSearchBox only gained machine rows. The findings below hold for main. Scratch files: roda-programs.

## 1. Why the first open is slow (installed 0.4.610 on a test PC)

From the code and %LOCALAPPDATA%\Roda\Logs\12-07-2026.log:

- **Each read of the installed programs costs 1.1 to 1.5 s**: user Start Menu 170-270 ms, all-users Start Menu 230-390 ms, Store apps 360-710 ms (logged by AppGrabberService).
- **It is read again and again, with nothing kept.** At start it ran twice in a row (ProgramsMenuFillService, then the menu). At 19:28:24 one open of the menu read the list three times back to back (about 2.5 s). The menu (ProgramsMenu.RefreshInstalled), the search box (FileSearchBox StaReader) and the start-up fill (ProgramsMenuFillService) each read it themselves. A lock makes them take turns, so the second and third callers wait.
- **The menu is only built on its first open.** UserControl_Loaded runs when the popup first opens: it builds the visual tree for every group, then starts the read. The "All programs" column only appears after that read is done (1.5 s or more), so the menu is rebuilt and grows while it is open.
- **Icons load one at a time, on first sight.** ApplicationInfo.Icon queues each icon on ManagedShell's single IconScheduler thread. My measurement (SHGetFileInfo on all 154 Start Menu shortcuts, the same calls in PowerShell): 2.7 s cold, 1.6 s warm. Uninstall shortcuts are the slowest (up to 330 ms each), but those are filtered out by name.
- Not measured inside Roda itself (the roda MCP server did not connect and I did not drive the control pipe). The numbers above are the log's and my own.

Fix ideas (not built):
- A. **One shared, cached list** in AppGrabberService. It is read once in the background at start (the fill service already does this read, 5 s after start). The menu, the search box and the "New" check all use that one list. It is refreshed when the Start Menu folders change (FileSystemWatcher on both folders, plus the package catalog's PackageInstalling/Uninstalling events for Store apps), not on every open.
- B. **Build the menu before it is first opened**: create the popup content hidden at start, so the first open only shows it.
- C. **Fetch the icons ahead of time**: after the list is read, load every menu item's icon in the background at low priority. Optionally keep an icon cache on disk (PNG per target path plus timestamp) so even the first open after a restart has them.
- A alone removes the 1.5-2.5 s wait and the menu jumping. A+C makes the first open instant.

## 2. Automatic categories: what exists

Today: ProgramSorter.GroupFor matches the shortcut's file name against Cairo's old built-in list (about 75 names, 7 groups). On first run it put 14 of the test PC's programs into Accessories 6, Internet 6, Media 1, Productivity 1. Everything else got no group.

The test PC has 144 Start Menu shortcuts (about 100 real programs once help, uninstall and readme entries are left out) and 12 Store apps. Sources, tried on the test PC:

| Source | Offline? | What it gives | On the test PC |
|---|---|---|---|
| Start Menu folder the shortcut sits in | yes | Windows' own groups: Administrative Tools (22), System Tools, Accessibility (5), Accessories, Windows PowerShell, Windows Kits (11), Visual Studio | about 45 shortcuts get a sure group for free |
| Chocolatey (C:\ProgramData\chocolatey) | yes | free-form tags per package (`browser`, `media player`, `editor`, `disk`, `sql`...) | choco 2.7.5, 65 packages. Its `.chocolatey\<pkg>\.registry` file stores the InstallLocation, so the shortcut target can be matched to the package: 35 shortcuts (about 17 programs) matched. The tags need a small tag-to-group table |
| Windows Uninstall registry entries | yes | name, publisher, install folder; **no category** | 102 of 144 shortcuts matched to an entry. Useful only as a key into a table, not as a category |
| winget | needs the network | manifests have Tags (and Moniker), **no category field** | **winget is not installed on this LTSC PC** (LTSC IoT has no App Installer). Its index (source.msix, a few MB) would have to be downloaded |
| Scoop | yes, if installed | bucket name only (main/extras/games/java/nerd-fonts): a very rough category | not installed on the test PC |
| Microsoft Store category | needs the network | a real category ("Productivity", "Music"...) per Store product, from the Store's catalog service | 12 Store apps here (Claude, WhatsApp, Terminal, WinDbg, Unity Hub, NVIDIA, Realtek...). Nothing on disk: the AppxManifest has no category |
| freedesktop / Flathub categories | offline if baked in | the standard Linux categories (AudioVideo, Development, Graphics, Network, Office, System, Utility, Game) | cross-platform apps here (Firefox, VLC, Blender, Sigil, Git, Python, Opera, Chrome, Inkscape-type) are in Flathub. These could be copied once into Roda's built-in table, with the license noted; no network at run time |
| Built-in table of well-known apps | yes | whatever we write | grows the 75 names. The best cover for common apps |
| Nothing | - | - | The owner's own apps (Dossier, PhotoCraft, WordCraft, PdfCraft, GridCraft, ArtCraft, JustManager, uniTerm, VMCreate) are in no catalog. They could carry their own category (an entry in a file next to the exe, or the shortcut's Description/AppUserModel properties), or be sorted once by hand |

Rough cover on the test PC if combined (folder rules + choco tags + a bigger built-in table): about 80 of the ~100 real programs, all offline. Store categories and winget would add only a few more here, and both need the network.

Raw outputs: roda-programs\match.txt (shortcut, choco package and tags, uninstall entry), folders.py output above.
