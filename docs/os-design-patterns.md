# OS design patterns: folders, and keeping the user apart from the system

Reference, 12 Dec 2026. A system engineer's analysis written in a Claude session: if a new operating system were
designed from scratch, how its folders would be laid out and how user files would be kept apart from system files.
It is background for Roda's own choices about where things are kept (cards 2770-2774, "Roda's folder"). **It decides
nothing**: where this page and a card disagree, the card wins (CLAUDE.md, "Newest wins").

## 1. What existing systems get wrong

Unix, Windows and macOS grew their layouts over time instead of designing them. They share three problems.

1. **Files are sorted by type, not by lifecycle.** Unix puts binaries in `/bin`, libraries in `/lib`, config in
   `/etc`, so one program is spread across five trees and a package database is needed just to know what belongs to
   it. Nothing can be removed cleanly, and ownership cannot be seen on the disk.
2. **Mutability is not enforced.** Older Windows programs wrote into `Program Files`, and Windows added file
   virtualization to hide it. On Linux, admins edit vendor files in `/etc`, so every upgrade becomes a three-way
   merge. Once the system and the local changes share one place, nobody can say what the system is.
3. **The user's home is a dumping ground.** Dotfiles, `AppData\Roaming`, `Local` and `LocalLow`, and `~/Library` mix
   the user's own work with program clutter. Caches that can be rebuilt sit next to data that cannot, so backups are
   either bloated or incomplete.

The lesson: **a folder should say which policy applies to what is in it, not what kind of file it holds.**

## 2. Five questions for every file

| Question | Answers |
|---|---|
| Who owns it? | vendor, machine admin, program, user |
| Who may write it? | nobody (signed), admin, the program only, the user |
| Can it be rebuilt? | yes (cache), partly (state), no (user data) |
| What is its scope? | the machine, one user, one user and one program |
| Should it follow the user to another PC? | yes (preferences, documents), no (GPU caches, window places per monitor) |

Each combination becomes one place with one policy: backup, sync, reset, quota, permissions, wipe.

## 3. A layout built on those questions

```
/system/<version>/        read-only, signed, checked at boot; A/B slots
/system/extensions/       signed add-on layers (drivers, codecs), apart from the base image
/apps/<app-id>/<version>/ read-only, signed bundles; several versions side by side

/machine/
    config/               admin overrides only, stored as differences from vendor defaults
    state/                logs, databases, queues (the useful part of /var)
    cache/                may be deleted at any time
/run/                     in memory only: sockets, locks, process ids

/users/<id>/
    files/                the user's own work; the only part the user normally sees
    config/               the user's OS preferences (synced, small, readable)
    apps/<app-id>/
        config/           settings the user chose      → backed up and synced
        state/            the program's own data       → backed up, not synced
        cache/            can be rebuilt               → never backed up
    secrets/              a stub only; secrets live in a key store, never in plain files

/volumes/                 removable and network storage
```

### Why it is built this way

- **The system is one immutable image**, versioned and signed (as ChromeOS, Fedora Silverblue and macOS's signed
  system volume do). Updates are atomic, going back is a restart, tampering shows. A factory reset is deleting
  `/machine/config` and `/users`.
- **Settings are layered:** vendor default (in the image), then machine policy, then the user's own. Only the
  differences are stored, so an upgrade never has to merge settings files. Listing a user's config folder shows
  everything they changed; resetting one program is deleting one folder.
- **Programs are self-contained bundles.** Install is adding a folder, uninstall is deleting it; no install script
  writes across the system. Per-user installs go in the user's own area, so a user needs no admin rights to install.
- **A program writes only in its own folder** (`users/<id>/apps/<its-id>/`). It reaches the user's files only through
  a file picker the user works, and choosing a file is what grants access (Android's scoped storage, Flatpak portals).
  This is the main protection of the user's data from programs.
- **Cache, state and config are apart on disk,** not only by naming convention, so backup works from paths alone.

## 4. Paths are not the interface

The part most designs skip. If programs write fixed paths, the layout can never change again; that is how
`C:\Windows\System32` came to hold the 64-bit files.

- Programs ask the system for a place (`config_dir(app)`, `user_documents()`) and never build a full path themselves.
- Each process gets its own view of the file system (Plan 9, Linux mount namespaces): the program sees `/config` and
  the system decides where that is. Sandboxing then comes with the design instead of being added later.
- Names in code are stable ids, not display names: translating "Documents" must never break anything.

## 5. Risks and trade-offs

1. **Immutability has a price.** Hotfixes, drivers outside the image and admin debugging get harder. Without a good
   extension layer, power users work around it and the guarantees are lost.
2. **Grants through the file picker annoy people.** Developers resist them, and users are frustrated when a tool cannot
   simply open a folder. A "whole folder" grant and a clear developer mode are needed, or it will be bypassed (as with
   macOS Full Disk Access).
3. **Bundles cost disk space and slow security fixes.** If every program ships its own OpenSSL, a fix means updating
   every program. Content-addressed storage (NixOS, OSTree) and shared, versioned runtimes help, and bring back some of
   the dependency work bundles were meant to remove.
4. **Per-user program data makes sharing hard.** A family photo library or a shared game install does not fit; an
   explicit shared area with its own ownership rules is needed.
5. **Compatibility pressure never ends.** Every ported program wants `~/.something` or `/etc/something`. Either each
   process's view fakes those paths (cheap, but forever) or the separation has a weak spot.
6. **Things get harder to find.** Hidden, generated paths are tidy, but users and helpers can no longer find anything.
   The system needs a plain way to show where a program keeps its data.

## 6. What this means for Roda

Roda is a shell on Windows, not an OS, so it cannot make Windows immutable or sandbox other programs. It can follow
the same patterns for what it owns itself. Observations, not decisions:

- **One folder, split by policy, Roda's stuff only** (7.6 a). Cards 2770A and 2774B already put everything Roda keeps in one folder the user
  chooses. Inside it, the split in section 3 (settings apart from state, state apart from cache, large files such as
  machines apart from all three) lets backup, moving (2772A) and reset work from folder names alone.
- **Ask for places, never build paths.** `Roda.Places.RodaFolder` (2770A step 1) is section 4 in practice: code asks
  for a place, and a test fails when code builds one itself. The same rule could cover every Roda place.
- **Store only what the user changed.** Defaults shipped with Roda, the user's choices stored apart; resetting a part
  of Roda is then deleting one file.
- **Spokes as bundles.** `<Roda folder>\Spokes\<Name>` (2771B) is the bundle pattern: one folder per Spoke, removed
  by deleting it, with its own data kept apart from its program files.
- **Show where things are.** Risk 6 applies: Settings' line "Roda's folder" (2773) is the place to show, in plain
  words, what is kept where.

## 7. The Roda folder as a way out of Windows (analysis, 12 Dec 2026)

The owner, 12 Dec 2026: Roda is a Windows shell with ideas of becoming a cross-OS shell, or an OS far down the line; the
Roda folder is how to break out from Windows' rules, since Roda already runs Linux, Android and Windows machines and
its own Spokes. This section reads the folder in that light. Analysis only: the questions in 7.6 are the owner's to
decide, and no card numbers are claimed here.

### 7.1 Where it stands

- `Roda.Places.RodaFolder` (2770A step 1, on the folder branch) names every place once. Today that means three roots:
  the Roda folder (`C:\Roda`: Machines, QEMU, Drivers, Android, Aesop Fenestra, scrcpy, named in `RodaDrive`), plus
  `%LOCALAPPDATA%\Roda` and `%APPDATA%\Roda` for settings, logs, updates, web data and AI profiles.
- 2771B to 2774B move Spokes, settings, logs and Roda itself into the one folder, anywhere the user chooses.
- Inside, the folder is sorted **by part** (QEMU, scrcpy, Android), the pattern section 1 calls the root problem. That
  works while everything runs on one Windows PC. It stops working as soon as the folder is to be copied, moved to
  another PC, or read from another OS, because nothing says which files can travel and which only work on this host.

### 7.2 The main point: portable versus bound to the host

For a cross-OS future, the most important split is not system against user. It is **what keeps its meaning on
another host** against **what only makes sense on this one**:

| Travels (the user's world) | Bound to the host (can be rebuilt) |
|---|---|
| Machine disks (qcow2 and raw read the same on Windows, Linux and macOS) and engine-neutral machine definitions | `qemu-system-x86_64.exe`, scrcpy, Aesop Fenestra, drivers: Windows builds |
| Roda's and the Spokes' settings, if stored as plain JSON with paths relative to the folder | Logs, caches, window places per monitor |
| Android apps' data, the user's files | Windows ACLs, the registry pointer (2774B), Hyper-V's own machines (registered in Hyper-V, not in the folder) |

If the folder is laid out along this line, copying it to a new PC, or later opening it from Roda on Linux, means
"rebuild the host side, keep the rest". If it is not, every move becomes a migration.

### 7.3 A layout for the folder

The layout from section 3, shrunk into one folder:

```
<Roda folder>\
    roda.json                 marks the folder: format version, folder id; lets any Roda recognise and adopt it
    System\<platform>\<version>\     Roda itself (win-x64 today; linux-x64 one day); replaced whole on update
    Parts\<name>\<platform>\<version>\   QEMU, scrcpy, Aesop Fenestra, drivers; fetched again on a new host
    Spokes\<Name>\<platform>\<version>\  program files only (2771B, one level deeper)
    Machines\<id>\            disks + machine.json, engine-neutral (the most valuable thing in the folder)
    Users\<roda-user-id>\
        Settings\             what the user changed, plain JSON, no absolute paths
        Apps\<spoke-or-app>\{Settings,State,Cache}   Spokes' and Android apps' own data
        Connections\          saved remote and tailnet machines, imported machines, paired phones; no secrets
    Hosts\<host-id>\          logs, caches, per-monitor places, the host's ACL record; never travels
```

`<platform>` folders let one folder carry Roda for more than one OS, or simply be fetched again on arrival.
`Hosts\<host-id>` holds everything that belongs to the PC and not to the user. Backup and moving (2772A) can then skip
`Hosts` and `Cache` by name, and skip `System`, `Parts` and `Spokes` because they can be downloaded again.

### 7.4 What breaking out of Windows really gives

Roda cannot make other Windows programs use its folder. Word still saves to Documents, and Windows still owns
`%USERPROFILE%`. So the folder does not replace Windows' world; it is **Roda's world, sitting next to it**: the
Spokes, the Android apps, the machines, and Roda's own settings.

The analysis suggested a further step: one set of user files (`Users\<id>\Files`) shared into every machine, so the
user's work would live in Roda and every OS Roda runs would be a view onto it. **The owner decided against it (12 Dec
2026, 7.6 a): "No, Roda's stuff only".** The user's own files stay where the user keeps them; the Roda folder holds
Roda's parts, Spokes, machines, Android apps' data and Roda's settings. Sharing a folder into a machine, if it comes,
is a per-machine setting pointing at any folder, not a place inside the Roda folder.

"Roda's stuff" means everything Roda makes or manages (the owner confirmed, 12 Dec 2026): **machines** (disks and
definitions in `Machines\<id>`; what the user saves inside a machine lives in its disk, so it is in the Roda folder
too) and **connections** (saved remote and tailnet machines, imported machines, paired phones). Passwords and keys
for those connections are the exception: they stay in a key store (Windows' Credential Manager today, perhaps
Spoke-Ego later), never as plain files in a folder that is meant to be copied by hand.

### 7.5 Risks specific to Roda

1. **Programs in a folder the user can write to.** 2774B puts Roda itself in the Roda folder, and Roda starts at
   sign-in. If an ordinary account can write `System\` or `Parts\`, any program running as the user can replace
   Roda's or QEMU's executables and survive restarts. `System\` and `Parts\` need the same protection as
   `RodaDrive`'s program folders (SYSTEM and Administrators write, users read and run), or Roda has to check signatures
   or hashes before it starts anything from there. This pulls against a per-user install without elevation; it
   should be settled in the 2774B build.
2. **Copying by hand loses ACLs.** A folder copied to a USB stick or another PC arrives without its permissions, so
   `Machines\<id>` would be readable by every account. MSJW: when Roda meets a folder (by `roda.json`), it re-applies
   its permissions itself, and says so only if it cannot.
3. **The folder may be missing at sign-in.** A drive letter can change, a USB stick can be unplugged, a network drive
   can be offline. The pointer (2774B) needs a fallback: Roda starts with defaults, says the folder is missing, and
   offers to find it. A shell that will not start because a drive is missing breaks the watchdog's promise.
4. **File systems.** exFAT and FAT32 have no ACLs, and FAT32 cannot hold files over 4 GB (machine disks). Linux is
   case-sensitive and Windows is not, so names in the folder must stay unique regardless of case. Roda should check
   the target in 2772A and 2773 before it moves anything there.
5. **Absolute paths in settings.** One stored `D:\Roda\...` path breaks both moving and cross-OS use. The test from
   2770A step 1 (no Roda folder built outside `Roda.Places`) can be extended to a second one: no absolute path
   written into the folder's JSON.
6. **User identity.** Windows SIDs do not travel to another PC or OS. `Users\<roda-user-id>` needs Roda's own user id,
   mapped to the host account on each PC; the identity store planned as Spoke-Ego (section 3z) is a natural home.
7. **The UI is WPF.** Roda's shell is WPF (from Cairo), which runs only on Windows. The folder can be made cross-OS
   long before the shell can. That is fine, and even useful: Ianitor/RodaPE, or a small Linux tool, can read the same
   folder first. But a cross-OS shell would mean a new UI layer, which is the largest single cost on that road.

### 7.6 Open questions (the owner's to decide)

- a. ~~Does the Roda folder hold the user's own files, or only Roda's parts, machines and settings?~~ **Decided 12 Dec
  2026, the owner: "No, Roda's stuff only".** No `Files` folder; the user's files stay outside the Roda folder.
  Machines and connections are Roda's stuff and stay in; their secrets go in a key store (7.4).
- b. One Roda folder per PC with a `Users` level inside, or one folder per user?
- c. Should the folder carry Roda for more than one OS (`System\<platform>`), or fetch the right build on arrival?
- d. Are machine definitions stored engine-neutral (a QEMU machine that opens on Linux with KVM as well as on Windows
  with WHPX), with the engine's command line made at start (`QemuCommandLine`)?
- e. When should `roda.json` and the `Hosts` split arrive: in the 2774B build (cheapest, since everything moves then
  anyway) or later?

### 7.7 A possible order

1. Finish 2770A to 2774B, using the 7.3 layout as the target, so that files move only once.
2. `roda.json` and adoption: Roda recognises a folder, re-applies permissions, rebuilds `Hosts`, and fetches missing
   `Parts` (MSJW).
3. Engine-neutral machine definitions (7.6 d).
4. Keep `Roda.Places` free of references so it can be built for plain `net10.0`; a non-Windows reader of the folder
   (RodaPE, Ianitor, or a Linux tool) is the first test that the folder really travels.
5. Only then a cross-OS shell, and far later Roda as an OS: an immutable image (`System`) with the Roda folder as its
   user partition. If the folder is designed now as if it were that partition, the OS step reuses it as it is.
