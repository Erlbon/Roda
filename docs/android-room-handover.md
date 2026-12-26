# The program panel's rooms and the Android room: handover

Decided 10 Dec 2026, cards 2650-2669 (ROADMAP section 3ad). First slice built the same day on branch
`claude/program-panel-android-apps-deaf0f`.

## What is built

- **Rooms (2662A, 2663A).** The program panel (left bar) has a tab row, Linux and Android (and Phone), when Roda has
  registered an Android room (`AndroidRooms.Current`, desktop build only). The panel remembers the last tab
  (`Settings.AppBarRoom`; an old "Programs" opens Linux). With only Linux there is no tab row. The Programs room was
  removed on 26 Dec 2026 (the owner), with "Pin to the program panel".
- **The Android room** copies Android's own app drawer (the owner: "copy the menu system from Android"):
  - a "Search apps" bar; a click in it takes the keyboard, Enter opens the first match, and Esc clears it;
  - a grid of four columns, with the icon and the name in small text beneath, A to Z;
  - a running app has an amber dot;
  - an app with no icon yet shows a circle with its first letter;
  - "Add APK..." at the foot.
- **The tile menu (Android's long press):**
  - Open (brings a running app forward), App info;
  - Window size, Open its files, Stop;
  - Remove...
- **App info (2668A)**, as Android's:
  - the icon, name, version and package;
  - Open / Remove / Stop;
  - storage (the app's size and its data's size, Clear cache, Clear data);
  - the window size (Phone, Large phone, Tablet; 2661B);
  - Open its files, and Pin.
- **The engine (2656A):** `Roda.Machines/AesopFenestra.cs`.
  - Roda only starts aesopfenestra.exe and reads what it prints.
  - Every call sets `AESOP_FENESTRA_PREFIX=C:\Roda\Android` (2654B). C:\Roda\Android is made private to the account (like
    a machine's folder) at the first add.
  - What the exe can do is read from `version --json`. An older Aesop Fenestra, which has no such command, still installs,
    lists (as text), launches and uninstalls; Roda greys out the rest ("Needs a newer Aesop Fenestra").
- **Finding Aesop Fenestra (2657A):**
  - the exe picked with "Use one I have..." (`Settings.AesopFenestraPath`), then `C:\Roda\AesopFenestra\aesopfenestra.exe`, then
    PATH;
  - "Get Roda's Aesop Fenestra..." looks up the latest release of Erlbon/aesop-fenestra, shows the size, and downloads only on
    a yes. It refuses a release without SHA256SUMS, or a package whose hash does not match;
  - no release exists yet, so it says so;
  - no setup window (2666A): the first "Add APK..." or start offers this window.
- **Start menu shortcuts (2651A):**
  - one per app in the user's own Start menu, folder "Android apps", with the app's icon;
  - the Windows app ID is `Roda.Android.<package>` (2658A);
  - arguments: `--prefix "C:\Roda\Android" launch --size <size> <package>`, with the size Roda's own Open gives (2661B). With
    an Aesop Fenestra that takes no size, neither has one;
  - the shortcut runs `aesopfenestraw.exe` when it sits beside aesopfenestra.exe;
  - when Roda lists the apps, also after a change of size, it writes a shortcut that is missing or has other arguments.
- **The green mark (2650A):** a small Android-green dot on the icon's corner. It shows on an Android app in the
  Programs menu and on a pinned one in the program panel. An app counts as Android when it is a shortcut in a Start
  menu folder called "Android apps".
- **Adding (2652B):**
  - "Add APK...", or dropping APKs on the panel; other dropped files are pinned as before;
  - Roda is the program for .apk files for the account (HKCU, Roda.ApkFile). Only an installed Roda.exe registers
    itself, not a build in a work folder;
  - a double-click runs `Roda.exe /add-apk <file>`, which hands the file to the running Roda (`ApkSignal`);
  - Roda then asks "Add OpenCalc 3.2.0 to Roda?".
- **An app that cannot start says why (F1).** With an Aesop Fenestra that has the word `error-file`, Open starts the app with
  `launch --error-file <file>` (a file in the temp folder; never a pipe, since a program whose pipe reader has gone
  stops). Nothing waits on the UI thread. When the app ends and the file holds something, its first line is shown in
  Roda's message ("{0} closed because of an error: {1}") and the whole text goes to Roda's log. Without the word nothing
  is shown, as before. An app started from its Start menu shortcut has no error file: Aesop Fenestra then shows a box of
  its own (F7).
- **An app is started once.** Presses on a tile while its app is being started do nothing (`_opening`): two copies would
  share one data folder. Roda brings the window to the front when it is there, since a double-click's second press
  otherwise leaves it behind the others.
- **The program panel closes when the app is in front** (`ToFront`), also for one that already ran: it lay over the left
  part of the app's window. It does not close at the press, since the second press of a double-click would then land on
  what lies behind it. A pinned panel stays, as the windows have their own room beside it.
- **The question after `Roda.exe /add-apk` (F2, F5).** It is Roda's own message with Yes and No, and it comes to the front:
  the copy of Roda.exe that the double-click starts gives any process the right to set the foreground window before it
  signals the running Roda (`ApkSignal`), and a Roda message with buttons activates itself. Not tried with a real
  double-click in Explorer. `Install` stops at the question; `Add` follows a yes, on a thread of its own.
- **Refusals from another signer (2667A):** Aesop Fenestra refuses the update, and Roda shows its message with the reason.
- **Removing (2660B):**
  - asks with the tick "Also remove its settings and data", unticked; the text above it says what happens to the data and
    follows the tick;
  - asks once per app: another press on Remove brings the open question forward;
  - with an Aesop Fenestra that cannot keep data yet, the tick is set and greyed, and the dialog says so;
  - the shortcut and any pin go.
- **"Android storage" in Places (2655A):** shown once an app has been added. It opens `C:\Roda\Android\storage`.
- **"Get apps from F-Droid" (2669A, 4230A-4235A),** built 23 Dec 2026 against the stand-in below. `AppBarPanel.Store.cs`
  draws, `AndroidRoomService.Store.cs` works, and the rules are `StoreRules` in `AndroidRoom.cs`.
  - Used in a Windows 11 virtual machine on 24 Dec 2026 with a real Aesop Fenestra (a build of 24 Dec 2026) and F-Droid's own
    list: the newest list, search, an app's page, OpenCalc got and used, Meditation Timer updated with its data kept, one app
    removed with its data and one without. Not tried there: a slow or broken line, a second screen, scaling above 100 %.
  - The line at the foot (4230A) says "Needs a newer Aesop Fenestra" when it is too old, and what is being fetched while the
    drawer is shown. A drawer with no apps, or no match, has a button to the same page.
  - The first fetch of F-Droid's list is a press on "Get the list (about 80 MB)". The size is a fixed text: Aesop Fenestra
    cannot say it before it has asked F-Droid.
  - The apps are rows (4231A), the ones updated last before a search (4232A). The size stands on the row, so the press
    on Get is the yes (411). A press on the row opens the app's page: warnings with F-Droid's reasons, the
    description as plain text, version, size, licence and package. Screenshots, what is new, permissions and links are
    not there.
  - Every warning is in words on the row and the page: parts for the phone's own processor (4234A), Google's services,
    and F-Droid's own (4235A). One that is new to Roda is shown with F-Droid's name for it.
  - `refresh`, `get` and `images` take turns, since Aesop Fenestra answers "busy" to a second one. A Get ends a fetch of
    pictures, which goes on afterwards. A Get of an open app waits until it is closed.
  - `get` does not refresh the list. A `get` that answers `index_stale` (the list is too old) or `gone` (the list names a
    file F-Droid no longer has) is followed by one `refresh` and one more `get`. A picture that failed with `offline`,
    `truncated` or `server` is asked for again at the next read of the list; one that failed for another reason counts as
    having none for the rest of the run.
  - An answer to an older search is dropped. What is being fetched goes on when the page or the panel closes.
  - Each step says what it does and for how long, also when its size is not known, and can be stopped until it installs.
- **Updates of the apps from F-Droid (4233A).** Used in the same virtual machine on 24 Dec 2026: by itself with the tick on,
  from "Get apps", and from "Roda and its parts".
  - With the tick "Update the apps by itself" at the foot of "Get apps" (on from the start), Roda looks once a day
    (`UpdateLook.cs`, `StoreRules.Look`) and updates the apps. An open app waits until it is closed. Taking the tick away
    stops what Roda began by itself.
  - Without the tick nothing is fetched unless asked. What has an update is still read from the list on this PC after a
    start, and counts for the mark on the Roda button and the Roda menu's line.
  - Nothing is looked for before F-Droid's list was fetched once by a press.
  - "Check now" looks at F-Droid too. "Roda and its parts" shows the apps with an update (`SettingsAndroidPanel.cs`), and
    "Update all" takes them after the parts and before Roda. An app's info page has "Update to ...".

## Docked apps (2664C, 4240A-4244A), built on branch claude/docked-android-apps

- A press on an app that docks (by its size, or "Dock in the panel" on its menu; a Tablet-size app opens in a window of its own)
  starts it with `launch --docked x,y,width,height` (device pixels, the spot in the room). Roda keeps the window over the spot
  with `SetWindowPos` and hides it with the panel; the app keeps running. A start from the Start menu or a file is not docked.
- The panel's width follows the room's height as the phone's screen does (`DockRules.Width`). The app's window includes the
  engine's Back bar, 40 DIP under the display.
- The room shows the app with a thin line above it: "All apps", "Open in its own window" and "Stop".
- The window bar and the panel's list keep a button for a hidden docked window (`Roda.Interop.DockedWindows`); a press opens
  the panel on that app, and keeps it open for the usual 5 seconds of a manual opening (`AppBarHost.ShowDocked`), so it does not
  close under the press when the pointer has just left it.
- When the panel ends (Roda quits, or the panel is turned off) every docked app gets its own window back, as after "Open in its
  own window" (`IAndroidRoom.LeaveDocks`); otherwise a hidden app would run with nothing to show it. Not a card: found in the
  virtual machine on 24 Dec 2026. A Roda that crashes or is ended from outside cannot do this, and an app left hidden that way
  stays hidden (adopting it from its `--docked` command line is not written).
- "Open in its own window" on a running docked app posts the window message `AesopFenestra.Undock` (registered by name) to its
  window; Aesop Fenestra gives it its title bar back and stops treating it as docked (item 8 below). The choice is remembered
  per app (`AndroidPlaces` in the settings).
- Stop and Remove on a docked app post `WM_CLOSE` to the window Roda kept, since a hidden window is not its process's main window.

## Not built yet (waiting on Aesop Fenestra, see the contract below)

- **Roda's Aesop Fenestra release (2657A):** needs the first release of Erlbon/aesop-fenestra with SHA256SUMS.

## What Roda asks of Aesop Fenestra (Erlbon/aesop-fenestra)

0. A global `--prefix <path>`. It goes before the command and wins over AESOP_FENESTRA_PREFIX, because a shortcut cannot
   set a variable.
1. `list --json`:
   `[{"package","label","version_name","version_code","launch_activity","source_size","data_size"}]`, with `label`
   as text.
2. `inspect --json <apk>`: the same fields, plus `signer_sha256`.
3. `icon <package> <out.png> --size 192`: the launcher icon as PNG, with adaptive icons drawn.
4. `uninstall --keep-data <package>`.
5. `launch --size phone|large|tablet [--error-file <path>] <package>`. The file gets the reason when the app cannot start
   or stops on an error, and the feature word is `error-file`. Roda reads only its first non-empty line for the user.
   The contract does not say when the file is written (Roda reads it when the process ends), whether the text is one
   line or several, or that nothing is written on a clean end (Roda takes no file as nothing to say).
6. Window title = the app's label; window icon = the app's icon; AppUserModelID `Roda.Android.<package>`.
7. Refuse an update from another signer, with a message naming the signature.
8. `launch --docked <x>,<y>,<width>,<height>`: a window without a title bar and without a taskbar button, not activated at start, at
   that place in device pixels (the size is the window's; the app keeps its own and is scaled into it). Roda moves and sizes it
   from outside while it runs. The window message `AesopFenestra.Undock`, posted to it, gives it its title bar and its own
   size back and ends the docked state. The feature word is `docked`.
9. `fdroid`, for "Get apps" (2669A). Only `refresh`, `get` and `images` may use the network.
   - The commands: `fdroid refresh`, `fdroid search [<words>] [--locale nb-NO] [--limit 50]`, `fdroid info <package>
     [--locale nb-NO]`, `fdroid updates [--locale nb-NO]`, `fdroid get <package>` and `fdroid images <package>...
     [--locale nb-NO]`. The words are one argument. No words = the most recently updated apps (4232A).
   - The first line on stdout is the whole answer, one JSON object. Roda does not read what comes after it.
   - `search`: `{"index":{"timestamp","stale"},"total","apps":[...]}`, each app with `package`, `label`, `summary`,
     `icon` (a file on this PC, or null), `version_name`, `download_size`, `license`, `anti_features` (ids), `blocks`
     (why it cannot run here), `warnings` (`native_code`), `google_services` (`none_found` or `possible`) and `update`.
     `info`: the same for one app, with `description`, and each anti-feature as `{"id","name","reason"}`. `updates`:
     `{"updates":[...]}`, each with `package`, `label`, `installed_version_name`, `version_name` and `download_size`. `get`: `{"package","version_name"}`. `images`:
     `{"images":[{"package","kind":"icon","path"}],"failed":[{"package","kind","id","error":{"code","message"}}]}`: it ends with exit 0 also when every picture failed, so Roda reads `failed`. `refresh`: any object. What Roda does not know, it skips; what is
     missing counts as not known.
   - `timestamp` is in milliseconds since 1970. `installed_version_name` in `search` and `info` is not used: Roda has it
     from `list`.
   - Progress is JSON lines on stderr: `{"progress":"download","done":1,"total":9}`. The steps are `download` (in
     bytes), `check`, `store` and `install`. Roda ends a run that has been silent for a minute (ten minutes in `check`
     and `store`). It stops a run by ending the process, never after the `install` line.
   - Exit code 0 or 1. A failure answers `{"error":{"code","message"}}`. Roda has its own words for `offline`, `server`,
     `gone`, `truncated`, `index_signature`, `index_rollback`, `index_format`, `index_stale`, `hash_mismatch`,
     `apk_mismatch`, `signer_mismatch`, `not_found`, `incompatible`, `downgrade`, `no_launcher`, `busy` and `disk`, takes
     `no_index` as "the list has never been fetched", and shows the message for any other.
10. `version --json`: `{"version","features":[...]}`. The words are prefix, list-json, inspect-json, icon, keep-data,
    size, app-identity, signer-check, clear-data, clear-cache, docked, fdroid and error-file.
11. `clear-data <package>` and `clear-cache <package>`.
12. `aesopfenestraw.exe`: the same CLI built as a windowless program, for shortcuts.

## Tests

All of them run without a window.

- `Roda.Machines.Tests/AndroidTests.cs`:
  - Aesop Fenestra's answers, both JSON and text, and those of its `fdroid` commands;
  - an `fdroid` run against a small .cmd: progress while it runs, a silent one, Stop, and never during an install;
  - the command lines and quoting, and a launch against a small .cmd: the error file is asked for only when the engine has
    the word, and holds the reason;
  - finding the exe, the shortcut names and paths;
  - the PNG-in-ICO file, SHA256SUMS, and the `/add-apk` command line;
  - one real shortcut written to and removed from a temp folder.
- `Roda.ActionCentre.Tests/AndroidRoomTests.cs`: the tabs, the remembered room, the drawer's order, search and
  columns, letters and sizes; and "Get apps": what the page shows, an app's one button, what each step says, and the
  warnings.
- `Roda.AppGrabber.Tests/AndroidMarkTests.cs`: the green mark's rule.

## The stand-in for Aesop Fenestra

`dev/aesopfenestra-stand-in` builds an aesopfenestra.exe that answers as the contract says, from made-up apps, with no network.
Pick it with "Use one I have..." to work on "Get apps" before Aesop Fenestra has its `fdroid` command. The top of its
Program.cs says how to see each case, among them an app that cannot start (`org.example.crash`, with `error-file`). It is not in Roda's solution and is never shipped.

## Open points (not decided; ask when they come up)

- C:\Roda\Android is private to the account that first adds an app. A second account on the same PC cannot use it,
  and Roda says so. 2654B does not say how several accounts share it.
