# Where programs-generated.tsv comes from

`programs-generated.tsv` maps known program names (and a few executable names) to freedesktop.org menu categories (Desktop Menu Specification 1.1, appendix A). It was generated once on 8 December 2026 from open data. Roda never uses the network at run time. Only open data went in: no program lists, paths or user names from any PC.

The script that made it is in `docs/programs-categories/generate-table/` (`generate_table.py`, plus `hand.tsv`, `keep_single.txt`, `drop.txt`). Run it with `python -I generate_table.py <scratch-folder> [<output-tsv>]`. It downloads into the scratch folder only.

## File format

Lines starting with `#` are comments. Every other line has three TAB-separated columns: `key`, `categories`, `source`.

- `key` is a program name normalised by Roda's rules (lowercase; remove the marks R, TM, C; remove parenthesised parts; every run of characters that is not a letter, digit, `+`, `#`, `.` or `&` becomes one space; drop version-like words and the words x64 x86 64-bit 32-bit 64bit 32bit arm64 beta preview portable; trim; trim one trailing dot). Or `exe:<file name>`, lowercase.
- `categories` are freedesktop names separated by `;`, main category first.
- `source` is one or more of `flathub`, `wikidata`, `hand`.

## Sources used

### 1. Wikidata (licence CC0)

- What: the public knowledge base. Endpoint: `https://query.wikidata.org/sparql`. User-Agent: `RodaTableGenerator/1.0 (https://github.com/Erlbon/Roda)`. Fetched 8 December 2026.
- Query A: all items that have a Flathub app id (property P4655) and an operating-system claim (P306) that is Microsoft Windows (Q1406) or a subclass or instance of it, with the English label. Result: 287 items. (Without the Windows condition there are many more, but Linux-only names were not wanted.)
- Query B: for each class in the table below, items that are an instance of that class (or a subclass) with a Windows OS claim and an English label, limit 600 per class. For video games (Q7889) the query used a direct Windows claim, ordered by number of Wikipedia articles, limit 400 (288 came back). In total 1315 distinct items. 42 class queries ran; these returned nothing: version control, audio converter, audio player, video converter, disk cleaner, media center.
- Only the English label and the class were used. Wikidata items without an English label were skipped.

Class to category mapping (when an item has several classes, the first row in this table wins):

| Wikidata class | Categories |
|---|---|
| integrated development environment (Q13741) | Development;IDE |
| version control (Q189439) | Development;RevisionControl |
| web browser (Q6368) | Network;WebBrowser |
| email client (Q570871) | Network;Email |
| BitTorrent client (Q21577192) | Network;FileTransfer;P2P |
| download manager (Q565428) | Network;FileTransfer |
| FTP client (Q3503189) | Network;FileTransfer |
| IRC client (Q10417670) | Network;IRCClient |
| instant messaging client (Q2462003) | Network;InstantMessaging |
| remote desktop software (Q1200186) | Network;RemoteAccess |
| news aggregator (Q498267) | Network;Feed |
| text editor (Q131212) | Utility;TextEditor |
| file archiver (Q25303924) | Utility;Archiving |
| password manager (Q1281199) | Utility |
| word processor (Q54277) | Office;WordProcessor |
| spreadsheet (Q183197) | Office;Spreadsheet |
| presentation software (Q2115026) | Office;Presentation |
| office suite (Q207170) | Office |
| file manager (Q732970) | System;FileManager |
| terminal emulator (Q1071233) | System;TerminalEmulator |
| emulator (Q202871) | System;Emulator |
| system monitor (Q1165574) | System;Monitor |
| disk cleaner (Q5282305), backup software (Q4839801), antivirus software (Q93249) | System |
| audio player (Q4819879) | AudioVideo;Audio;Player |
| video player software (Q1637192) | AudioVideo;Video;Player |
| media player software (Q210337), media center (Q1194334) | AudioVideo;Player |
| digital audio workstation (Q1060750) | AudioVideo;Audio;AudioVideoEditing |
| video editing software (Q1373429) | AudioVideo;Video;AudioVideoEditing |
| audio converter (Q4819859), CD ripper (Q1023097) | AudioVideo;Audio |
| video converter (Q5156020) | AudioVideo;Video |
| image viewer (Q860676) | Graphics;Viewer |
| raster graphics editor (Q2351962) | Graphics;RasterGraphics |
| vector graphics editor (Q1155404) | Graphics;VectorGraphics |
| 3D modeling software (Q3653635) | Graphics;3DGraphics |
| mathematical software (Q1639024) | Education;Science;Math |
| chemistry software (Q4497736) | Education;Science;Chemistry |
| game launcher (Q124024028) | Game;LauncherStore |
| video game (Q7889) | Game |

Antivirus, backup and disk cleaners go under System, as rescue and repair tools do. Password managers get plain Utility, because the spec has no clean category for them.

### 2. Flathub appstream (names and categories only)

- What: Flathub's catalogue of Linux apps. File: `https://dl.flathub.org/repo/appstream/x86_64/appstream.xml.gz` (11.5 MB, 4166 apps). Fetched 8 December 2026.
- Used for: the `<categories>` of each app whose Flathub id appeared in Wikidata query A (Windows plus Flathub id), and its `<name>` as a second key. No other Flathub apps were taken, so Linux-only programs are not in the table.
- Licence: the downloaded file carries no `metadata_license` element on its entries (not found in the file), so no licence is stated there. Only facts were taken from it: a program name and its category names. No descriptions, summaries, icons or screenshots were copied.
- Mapping: only names from spec appendix A are kept. Toolkit and desktop names (GTK, Qt, KDE, GNOME, Java and so on) and the markers Core and ConsoleOnly are dropped. The first main category Flathub lists becomes the main category. If Audio or Video is present, AudioVideo is added.
- Where Flathub and the Wikidata class disagree, Flathub wins and the source tag is `flathub,wikidata`.
- 251 Wikidata items got Flathub categories. 25 had a Flathub id that was not in the file, and fell back to the Wikidata class (if any).

### 3. Hand rows (`hand.tsv`)

About 650 rows written by hand from general knowledge of common Windows programs: vendor-prefixed names ("mozilla firefox"), Microsoft Office, Windows built-in tools, well-known exe names (140 `exe:` keys), and common programs Wikidata did not give (7-Zip, VLC and so on). They win over the other sources when they differ. Source tag `hand`. Rows that agree with another source carry both tags.

## Sources not used

- winget-pkgs (MIT) tags: not used. Its manifests are spread over a very large repository and tags are free text. A modest-request way to read them was not found, so it was skipped.
- Chocolatey tags: not used, for the same reason. Nuspec licences vary per package.
- Debian tags (debtags): not used. Debian packages are Linux builds, with no Windows claim to check.

## Counts

- Lines in the table: 1371. Of these 1231 are program names and 140 are `exe:` keys.
- By source tag: hand only 565; Wikidata only 549; Flathub plus Wikidata 176; Flathub plus Wikidata plus hand 34; Wikidata plus hand 47.
- By main category: Game 265, Network 202, System 184, Development 155, AudioVideo 143, Graphics 121, Office 115, Utility 94, Settings 39, Education 37, Science 16.

## What was removed after generation

Starting from about 1920 lines, the following were removed:

- 28 keys with non-Latin letters (Arabic names, for example). Roda matches Start Menu names in Latin script, and these were translations.
- 455 single-word keys that came from Wikidata only. A one-word key matches every program that starts with that word, and many of these words are common ("mail", "edit", "ghost", "reason"). Only about 60 hand-checked distinctive names were kept (`keep_single.txt`).
- 18 keys that are Emacs packages, "mode" entries or contain "version".
- 48 keys listed in `drop.txt`, each with a reason: generic words ("security", "arena", "zip"), libraries and theorem provers that are not desktop programs, command line helpers, server products, and wrong categories (an IRC class on "abc", a game class on "epiphany").
- About 25 rows removed from `hand.tsv` before the run, for being too generic ("word", "access", "files", "settings", "java", "go", "wine", "signal", "element"...).

## To check by a person

- Wikidata classes are noisy. About 265 Game rows are mostly mobile or indie titles found by Wikidata class only; they match exact names so they are harmless, but not checked one by one.
- Multi-word Wikidata-only rows (for example old Adobe, Corel and Borland products, and some Emacs-like or Linux tool names) were read through once, not verified individually.
- Hand rows with short keys ("avg", "eset", "vim", "idle", "git", "zoom", "steam", "python") match any program whose name starts with that word.
- Wikidata may carry wrong or out of date Windows claims.

## often-removed.tsv (2388A, 8 Dec 2026)

The edit mode's "often removed" tag. Not part of the category table above.

- Source: Win11Debloat by Raphire, https://github.com/Raphire/Win11Debloat, file `Config/Apps.json` at commit
  a4549167bbae9729d57a49643cfc4dca9f64e009 (read 8 Dec 2026). The project has no `Appslist.txt` any more; the app list
  is `Config/Apps.json`.
- Licence: MIT (its `LICENSE` file, read before copying: "Copyright (c) 2020 Raphire"). The notice is kept word for
  word at the top of `often-removed.tsv`, as the licence asks.
- Taken: the 82 package names Win11Debloat removes by default (`"SelectedByDefault": true` and `"RemovalMethod":
  "Appx"`; one entry names two packages). Left out: the ones it only offers ("optional" and "unsafe", such as Paint,
  Calculator, Terminal and the Store) and its WinGet ids, since Roda matches offline by package name.
- Roda's own lines: Skype and Skype for Business, as retired programs (the owner's decision 2388A names Skype).
- Matching (Roda's rule): a Store app when its package name contains the id, case ignored; a desktop program when its
  menu name is the id.
