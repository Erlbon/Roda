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

- **One folder, split by policy.** Cards 2770A and 2774B already put everything Roda keeps in one folder the user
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
