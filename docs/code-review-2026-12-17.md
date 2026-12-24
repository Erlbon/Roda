# Roda code review, 17 Dec 2026 (main at 9b0b5367, PR #358)

A read-only review of all of Roda's own code: 795 C# and XAML files plus the build files, installer, hooks and scripts, about 7.6 MB, split into 18 parts. Nothing in Roda was changed. Each card below is one fix, with the owner's answer of 17 Dec 2026 (Yes, No or Later).

**How it was checked.** 18 reviewers (Sonnet) each read one part in full against the repo's `CLAUDE.md` and `AGENTS.md`, your code rules, and the common button and icon standard: `docs/design.md` section 6 (IconFrame, 3280D to 3285A), the section 12 checklist, and `docs/flyout-template.md` (3150A to 3155A). Then a second set of agents checked every finding against the code and tried to prove it wrong. Of about 270 findings, a handful were wrong outright and many were corrected: line numbers, severity, cause, or a fix that would itself have broken something (05.15, 13.5, 18.15). The cards carry the checked version. The numbers in brackets in each title are the reviewers' own ids, so the working files (kept outside the repo) can be traced.

**Not checked.** Nothing was built or run, so every claim is from reading the code. The cards under "Needs a run to settle" say which run would decide them. The Spokes (Erlbon/Spoke-*) and ThirdParty submodules are not in this review: they come next, as you asked. Where a keyboard point is the decided, not-yet-built 3153A, the card says so and covers only the rest. The "tests never show a window" rule the reviewers were given comes from your Ianitor rule. Roda's own docs do not state it.

**Card numbers** run from 3400, after the highest number claimed in `docs/action-centre-handover.md` (3329; 3300 to 3319 are kept free for parallel threads). The range 3400 to 3655 is claimed in the handover.

**Effort:** small = under 2 minutes of work, medium = up to 10, large = more than 10.

**Overall.** No part is in bad shape, and most findings are low. The serious ones cluster in three places. First, everything that runs as administrator: the startup admin job file, files run elevated from folders the user can write to, and downloads trusted on their own checksum. Second, stores that turn a broken file into an empty one and then save over it: machines, part records, clipboard history and tasks. Third, the button standard, which is new. Its own classes still miss states (FlyoutRow, the close cross, focus after a click), and many older controls (Programs menu, Settings cards, status panel, volume rows) are mouse-only Borders with their own hover looks. My recommendation is to take sections 1 to 3 first, then the button standard as one sweep, and the rest in batches.


## 1. Security

### 3400. The elevated "/startup-admin" copy trusts a job file in the user's temp folder (06.1, 12.1)
- **What:** `src/Roda/StartupAdminLauncher.cs:34-45` writes `job.json` under `%TEMP%\roda-startup-admin-<guid>` and starts Roda with `runas`. `src/Roda.ActionCentre/StartupAdmin.cs:34-62` reads it and uses `job.Item`, `job.QuarantineFolder`, `job.Turned` and `job.Out` as they are. `StartupTurnOff.cs:96-107` moves `item.OffWhere`, `124-128` opens any registry path from `OffWhere`, `134` and `196` build `schtasks /Change /TN "<OffWhere>"` by string joining, and the undo path `172-184` moves `t.Extra` to `t.Data` (both free). `StartupAdmin.cs:60` writes `job.Out` (and `job.Out + ".log"`, line 45 and 51) with administrator rights. `StartupAdminLauncher.cs:26-27` also runs any existing file path given on the command line. Part 12 found the same hole as 12.1; the verifier of part 12 judged 06.1 the more accurate version (it names the undo path and the log file; 12.1 wrongly says four actions, there are three: read, turnoff, undo).
- **Why:** any process of the same user can change the job file while the UAC prompt is open. The user clicks Yes on a prompt that names Roda, and the elevated copy then moves any file, changes any registry value, adds extra schtasks arguments or writes a file anywhere as administrator. It needs the user to be turning something off as administrator at that moment, and Windows itself does not treat same-user UAC as a security boundary, but the prompt does what the file says.
- **Fix:** pass only the action and the entry id (for undo the log entry id) on the command line. The elevated copy re-reads the startup list or the turn-off log itself and takes `OffWhere`, `Data` and `Extra` from there. It derives the quarantine folder and the answer path itself and rejects a task name with a quote. Skip 12.1's ACL and validation-list version, and the symlink point is not needed. The existing test (`VigilTests.cs:296-325`) feeds paths through the job file, so it must change with the fix.
**Effort:** large. **Recommendation:** Yes (the one high security item; the prompt makes it a real admin write for same-user malware).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3401. Setup exes are never signature-checked, and Roda's own setup is not re-hashed before it runs (03.1, 06.9)
- **What:** downloads are accepted on the release's own `SHA256SUMS` and the GitHub digest of the same release (`ReleaseFetch.cs:136-170`, `Releases.cs:152-160`). The reviewer said the signature check applies to a `setup` part when `signer` is set. That is wrong, it is worse: `SpokeManager.cs:241` builds the `vet` check, `242-243` runs `RunSetup(zip, folder, part.Check)` and never passes it; only the zip branch (245) uses it. So a setup (Inno exe) part is never signature-checked, with or without `signer`. `SpokeManager.cs:246` still logs "every .exe and .dll is signed by ..." on that path, which is untrue there. `PartSignature.cs:1-6` says Roda's own setup is outside the check. `RodaUpdater.cs:136-150` `RunSetup` starts the downloaded file without hashing it again. `SettingsUpdatesPanel.cs:71,156` hand `PageUrl` (`html_url`, `Releases.cs:143`) to `ShellHelper.StartProcess` unchecked.
- **Why:** someone who can publish to the release (stolen token) replaces the exe and `SHA256SUMS.txt` together, and every check passes. Same-user malware can also swap the file between the check and the "Go on" click. The hash proves the file arrived intact, not who built it.
- **Fix:** requiring `signer` in `ReadEntry` is not enough. `RunSetup` needs a signature check on the setup exe itself before it starts, fix the false log line at `SpokeManager.cs:246`, re-hash right before `Process.Start` in `RodaUpdater.RunSetup`, and reject a `PageUrl` that does not start with `https://github.com/`.
**Effort:** medium. **Recommendation:** Yes (the signature gap on setup parts is real; the URL check is cheap).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3402. Elevated "Clean" runs python.exe and peroxide.py from a folder the user can change (07.1)
- **What:** The Clean button starts `python.exe` and `app\peroxide.py` from the PEroxide part folder with `Verb = "runas"` (`src/Roda.MenuBar/FreeSpace/FreeSpaceWindow.cs:326, 434-440`). The part folder is made through `SpokeManager.cs:238-239` -> `RodaDrive.cs:62` -> `RodaFolderAccess.cs:54`, which gives the signed-in user Modify. The part has no `signer` (`spokes.json:145-154`). This ACL is only set when the folder is first created (`RodaDrive.cs:59-62`).
- **Why:** Any program running as the user can swap `peroxide.py` or `python.exe`. The next Clean shows a UAC prompt and the swapped code then runs as administrator. For a standard user with an admin prompt this is a real escalation. For an administrator it is one UAC click.
- **Fix:** For parts Roda runs elevated, give Users read-only on the folder (no Modify). This is the cheapest part of the fix. A hash check of the two files before the elevated start is the stronger option.
**Effort:** medium. **Recommendation:** Yes (real elevation path, small ACL change).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Not built yet (17 Dec 2026): as worded the card gives no protection; the owner decided the real fix (an elevated install step into %ProgramFiles%) is required and put it in the roadmap, section 3bb. Until then the gap is accepted. Plan written 17 Dec 2026 (design points 3807-3809 asked of the owner); build waits on his answers. Built 17 Dec 2026 (PRs 416 and 421, decisions 3807A-3809A, 3824A-3826A): PEroxide elevates only from the protected copy. Not run: UAC, the elevated step, a real Program Files install.

### 3403. Typographic quotes break out of the elevated PowerShell script (10.2, 10.13)
- **What:** `PsLiteral` doubles only the ASCII `'` (`NetworkService.cs:276`, in Roda.MenuBarExtensions). `IsSafeConnectionName` rejects only control characters (273-274). The script is built at 318 and 381-384 and run elevated through `-EncodedCommand` by `RunElevatedPowerShell` (279-308). It is reached only when the user is not admin (314, 379). No test mentions `PsLiteral` or `IsSafeConnectionName` (10.13, grep over all src).
- **Why:** A connection named with a curly apostrophe (for example `the owner’s LAN`) can end the single-quoted string early. The script then fails after the UAC prompt, or runs the rest of the name as PowerShell code. That U+2018/2019/201A/201B end a PowerShell single-quoted string is the verifier's knowledge of PowerShell, not seen in the repo. Renaming an adapter needs admin, so this needs a hostile name already in place.
- **Fix:** In `PsLiteral` double each of `'`, `‘`, `’`, `‚`, `‛`. Then add one test for quotes and control characters (make the script builders internal static, or use InternalsVisibleTo).
**Effort:** small. **Recommendation:** Yes (elevated script injection, a one-line fix).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3404. Programs run as administrator from a folder the installing user can write (18.1)
- **What:** `Installer/Roda.nsi:111` gives the installing user Modify on `$INSTDIR`. Roda then elevates files from that folder: the uninstaller runs `runas $INSTDIR\Roda.exe` (`Roda.nsi:383`) and falls back to `runas $INSTDIR\RodaSearchHost.exe` (`:402`, only when the protected `%ProgramFiles%\Roda\SearchHost` copy is missing, `:399-403`). The same pattern is in code: `src/Roda.Programs/ProgramsService.cs:226` sets the helper to `AppContext.BaseDirectory\RodaPrograms.exe` and `:264` starts it with `runas`; `src/Roda.DynamicDesktop/InfoStamp/InfoStampService.cs:316` starts `runas` on `Environment.ProcessPath`.
- **Why:** any process running as that user can swap `RodaPrograms.exe`, `Roda.exe` or `RodaSearchHost.exe` and wait. The next UAC prompt names the program the user expects, so they approve it and the swapped file runs as administrator. The comment at `Roda.nsi:397` and the 2825 note say Roda must not elevate a user-writable binary. Whether UAC consent is enough protection is your call (threat model).
- **Fix:** elevate only from a protected copy (the `%ProgramFiles%\Roda\SearchHost` pattern from 2825) for all four places, or do not give the user Modify on the elevated files. Removing the `:402` fallback and `:383` alone is not enough, because `ProgramsService.cs:264` and `InfoStampService.cs:316` stay open.
**Effort:** large. **Recommendation:** Yes (a real elevation gap; you decide how much UAC consent already covers).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Not built yet (17 Dec 2026): as worded the card gives no protection; the owner decided the real fix (an elevated install step into %ProgramFiles%) is required and put it in the roadmap, section 3bb. Until then the gap is accepted. Plan written 17 Dec 2026 (design points 3807-3809 asked of the owner); build waits on his answers. Built 17 Dec 2026 (PRs 416 and 421): the program helper, the W11PPI switch and the uninstaller elevate only from protected copies. Not run: UAC, the NSIS compile (makensis not installed), a standard user.

### 3405. SSH jump tunnel builds its command line from unchecked text (14.2)
- **What:** `src/Roda.Machines/SshTunnel.cs:52` builds one argument string with `{remoteHost}` and `{dest}`, and `:73-77` starts `ssh.exe` with `UseShellExecute = true`. `Remote.IsSafeSshToken` (`Launchers.cs:383-386`) is used in ConnectSsh, ClientPrograms, WakeOnLan and QueryShadowSessions, but not here. Callers `MachinesService.cs:747, 783, 852` pass the host from `ParseHostPort(m.Remote.Address...)` with no check.
- **Why:** a computer address like `x -o ProxyCommand=calc` becomes ssh options, so ssh runs a chosen command when you click Connect on a computer behind a jump gateway. The `.rdp` import route needs a crafted file; whether an import can put such text in the address was not read (RemoteImport not opened).
- **Fix:** build an `ArgumentList` with `UseShellExecute = false` and `CreateNoWindow = false` (the window must stay visible for passphrase prompts). Check `remoteHost`, `jump.Host` and `jump.User` with `Remote.IsSafeSshToken` and put `--` before the destination. Add a test with a hostile address (QuadrumTests.cs:185-193 checks only a normal one).
**Effort:** medium. **Recommendation:** Yes (command-line injection at a file boundary).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3406. "setting set" over the control channel can set a program path (04.3)
- **What:** `ControlCommands.cs:584-589` blocks only `FileManager`, `EnableDeveloperTools` and `KeepDeveloperChannelOn`; `605-616` sets any public get/set property. `Settings.Android.cs:19` `WineDroidPath` is a program path. `AndroidRoomService.cs:105` and `WineDroid.cs:268-286` take it as the first candidate and `File.Exists` picks it; it is started with `Process.Start` (`:375`, `:401`).
- **Why:** anything that can talk to the Developer channel can make Roda start a program of its choosing.
- **Fix:** add `WineDroidPath` to the block list now; later flip the list to an allow list of the settings the tests and scripts really need.
**Effort:** small. **Recommendation:** Yes (one word added to the list).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3407. The history key is put on the clipboard without privacy flags (05.11)
- **What:** `HistoryKeyWindow.cs:192-196` calls `SetDataObject(_key.Value, true)` with no privacy format. `EnableClipboardHistory` defaults to true (`Settings.Clipboard.cs:6`), and the default excluded apps are only four password managers (`ClipboardModels.cs:69-74`). The verifier did not trace the monitor to the record call.
- **Why:** the key can end up in Windows clipboard history, cloud sync and Roda's own clipboard history.
- **Fix:** set the data with the `ExcludeClipboardContentFromMonitorProcessing` and `CanIncludeInClipboardHistory = 0` formats Roda already honours, and clear it after a short time.
**Effort:** small. **Recommendation:** Yes (secret on a synced clipboard; small fix).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3408. Loose XAML from the data folder runs code (themes and icon sets) (01.21, 05.12)
- **What:** `IconSets.cs:88-91` and `RodaApplicationThemeService.cs:28-31, 333-361` load `new ResourceDictionary { Source = ... }` from the app folder and the data folder. Loose XAML can in principle run code (`ObjectDataProvider`); the verifier did not run a test XAML to see if it can here. The set name is checked for path characters (`IconSets.cs:55`). The cited `GarrioOptions.cs:410-414, 426` do not exist (file has 64 lines).
- **Why:** a set the user downloads would be a program. A same-user write is already trusted, and in the PE everything already runs as SYSTEM, so no privilege boundary is crossed (the SYSTEM claim of 05.12 is not shown).
- **Fix:** document "only install sets you trust" at the picker, or verify with a test XAML before building a restricted reader.
**Effort:** medium. **Recommendation:** No (no new right is gained; a note is enough unless a test XAML shows code runs).
**Answer (the owner, 17 Dec 2026):** No.

### 3409. Elevated W11PPI switch writes into a ProgramData folder a standard user can pre-create (06.10)
- **What:** `src/Roda/W11ppiPanelSwitch.cs:36-62` runs `Directory.CreateDirectory`, `File.WriteAllText` and `File.Delete` under `%ProgramData%\Roda` with fixed names.
- **Why:** a standard user can create that folder (or a junction) first, so the elevated write or delete lands where the user chose. The file name and text are fixed, so the reach is small.
- **Fix:** if the folder exists and is not owned by Administrators/SYSTEM or is a reparse point, do not use it.
**Effort:** medium. **Recommendation:** Later (confidence low, reach is a fixed-name file).
**Answer (the owner, 17 Dec 2026):** Later.

### 3410. Folder-move helper builds a cmd line with `%VAR%` from path strings (05.16)
- **What:** `RodaFolderHandover.cs:255-261` builds a quoted `cmd.exe /c rd /s /q` line. `%VAR%` expansion is real.
- **Why:** a caller that can start `Roda.exe /move-folder` already runs as the same user and could delete the folder directly, so there is no privilege gain.
- **Fix:** reject or escape `%` in `_to` if this code is touched anyway.
**Effort:** small. **Recommendation:** No (no gain for an attacker; do it only when editing the file for 05.15).
**Answer (the owner, 17 Dec 2026):** No.

### 3411. Clipboard privacy check is not tied to the data that is then read (09.1)
- **What:** `WindowsClipboardMonitor.cs:114-118` checks the sequence number, then `:120-121` queues `ReadClipboardOnStaThread(sequenceNumber)`. That method (`:166`) takes `uint seq` and never uses it. `InspectClipboard` (169) and then the WPF reads (193-227) reopen the clipboard, and `_onCapture` (127) runs with no recheck.
- **Why:** If a password manager puts a secret on the clipboard with the "exclude from history" flag between the check and the read, the flags inspected can belong to one item and the text read to another. A secret meant to be skipped could be stored. Reduced: a newer `WM_CLIPBOARDUPDATE` cancels the older handler's token (`WndProc` 82, `ct` at 123), so only the synchronous inspect-then-read block and an already queued job remain open.
- **Fix:** In `ReadClipboardOnStaThread` take `GetClipboardSequenceNumber()` before `InspectClipboard` and again after the read. If either differs from `seq`, return `ReadStatus.Skipped`.
**Effort:** small. **Recommendation:** Yes (privacy of secrets, small fix).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3412. Repair-stick driver search trusts any "Fixed" disk, and the comment overstates it (09.12)
- **What:** `DriverFinder.cs:106-107` says only Fixed drives are searched "so untrusted removable media cannot inject SYSTEM drivers". `:76-93` passes each found INF to `drvload`. `NetworkLogic.InfServes` only matches hardware IDs as text; there is no signer check in this file. USB hard disks report `DriveType.Fixed` (Windows behaviour, from the verifier, not from the repo).
- **Why:** A plugged-in external disk can supply the driver that WinPE loads as SYSTEM. In the PE repair stick this is a deliberate trade-off, but the comment promises more than the code does.
- **Fix:** At least show the chosen INF's path and ask before `drvload`, or skip USB bus disks. Correct the comment either way.
**Effort:** small. **Recommendation:** Later (deliberate trade-off on the repair stick; fix the comment now).
**Answer (the owner, 17 Dec 2026):** Later.

### 3413. RodaPE gives Wi-Fi profiles from the stick to Windows unchecked (10.12)
- **What:** `NetworkService.cs:1114-1122` reads every `wifi-*.xml` and passes it to `WlanSetProfile(_handle, ref iface, 0, xml, null, true, ...)` with no shape check. The verifier did not read what `BuildProfileXml` writes.
- **Why:** Whoever can write a file to the stick can add an auto-join profile that sends the PC to a network they run. A stick holder can do worse already, so this is hardening only.
- **Fix:** Accept only the XML shapes `BuildProfileXml` writes: a name matching the file's hex name, and `connectionMode` as written.
**Effort:** small. **Recommendation:** Later (hardening; a stick holder has other ways in).
**Answer (the owner, 17 Dec 2026):** Later.

### 3414. Windows Hypervisor switch-on starts powershell.exe by bare name, elevated (14.10)
- **What:** `src/Roda.Machines/Whpx.cs:35-39` starts `powershell.exe` with `UseShellExecute = true` and `Verb = "runas"`. The full System32 path is used at `RemoteDesktopSetup.cs:231, 245` and `HyperV.cs:257` (three copies of the same path building). `NewMachine.cs:143` also uses the bare name, but not elevated.
- **Why:** a `powershell.exe` planted in Roda's folder or the working folder would run elevated after you accept the UAC box. It needs write access to those folders.
- **Fix:** use the full path, through one shared helper that also removes the three path copies.
**Effort:** small. **Recommendation:** Yes (cheap, and removes duplicate code).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3415. Spoke dispatcher install script: no kill on timeout, no integrity check (13.13)
- **What:** `src/Roda.FeatureDesktops/FeatureDesktopHost.Ai.cs:198` runs `powershell.exe -NoProfile -ExecutionPolicy Bypass -File ...\Spokes\Spoke-Struo\dispatcher\install.ps1`. After the 30 s `WaitForExit` (`:201`) the process is not killed. The Start/Remove button asks first (`JobsButton.cs:405-416`).
- **Why:** a hung install leaves PowerShell running. The Spokes folder is under the Roda folder (user level), so anyone who can write there already runs code as you; no privilege line is crossed. Whether another account can write the folder (machine-wide install) was not checked.
- **Fix:** call `Kill()` on timeout. A hash check of the script is optional.
**Effort:** small. **Recommendation:** Yes (the `Kill()` only; skip the hash).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3416. Another account can pre-create a user's Home folder and lock them out (15.3)
- **What:** `src/Roda.Places/RodaFolderAccess.cs:37-39` lets signed-in accounts create folders under Home, with CREATOR OWNER full control. `EnsureHome` (`RodaFolder.cs:149`) returns an existing folder without checking who owns it.
- **Why:** on a PC with several accounts, account A creates `Home\B` before B signs in. B then gets no inherited rule on it, only SYSTEM, Administrators and A, so B cannot use their own Roda Home. This is a lock-out, not a leak (the verifier corrected the story). Only multi-user PCs.
- **Fix:** in `EnsureHome`, check the owner of an existing per-user folder and repair or refuse when it is not that user (or SYSTEM/Administrators).
**Effort:** medium. **Recommendation:** Later (multi-user PCs only, no data exposed).
**Answer (the owner, 17 Dec 2026):** Later.

### 3417. Job answer path check lets a sibling folder through (17.3)
- **What:** `src/Roda.Ai/JobQueue.cs:274` checks `full.StartsWith(Path.GetFullPath(root), OrdinalIgnoreCase)` with no trailing separator, so `..\dispatcher-evil\x` passes.
- **Why:** a job file can make Roda read a file in a sibling folder whose name starts like the root. The effect is read-only (the text is shown as the answer).
- **Fix:** compare against the root plus `Path.DirectorySeparatorChar`; add a test with a sibling that shares the prefix.
**Effort:** small. **Recommendation:** Yes (one line).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3418. Dispatcher prototype writes private run data into a tracked, un-ignored folder (18.10)
- **What:** `docs/code-room-dispatcher-prototype/dispatcher.ps1:10` (dispatcher.log), `:22-24` (queue, running, done, logs), `:27-28` (`heartbeat.txt` with `$env:USERNAME`); `statusline-dump.ps1:6,9`; `tests/ancestry.ps1:2,19`. `.gitignore` has no entry for any of them.
- **Why:** `git add .` or `git add docs` can commit a user name, drive paths and Claude Code session JSON to the public repo. The pre-push hook does not look for them.
- **Fix:** add the output names to `.gitignore`, or write under `$env:LOCALAPPDATA`.
**Effort:** small. **Recommendation:** Yes (public repo, cheap).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3419. Part files and setup get no checksum file in the repo's CI build (18.12)
- **What:** `Installer/Make-PartFiles.ps1:36-39` only prints hash lines. `.github/workflows/build.yml` (Part files step `:69-72`, uploads `:82-104`) uploads `out/parts` and `RodaSetup_x64.exe` with no `SHA256SUMS.txt`.
- **Why:** the real release script (outside the repo, `roda-release-next/build-release.ps1:49-54, 68-69`) does write `SHA256SUMS.txt` for setup, zip, spokes.json, wallpapers zip and the RodaPE zip. So the release is covered. What remains: the sum-writing lives outside the repo, and the manual `build.yml` artifacts carry no sums. `build.yml` is manual-trigger only (`:15-16`).
- **Fix:** at most, write `SHA256SUMS.txt` from `Make-PartFiles.ps1` so the release does not depend on a script outside the repo.
**Effort:** small. **Recommendation:** Later (not a release risk today).
**Answer (the owner, 17 Dec 2026):** Later.

### 3420. build.yml: NSIS from Chocolatey and actions by tag, on a build meant to be signed (18.13)
- **What:** `.github/workflows/build.yml:57` runs `choco install nsis -y` (only when `makensis` is not found, `:54-59`) with no version or checksum. Actions are pinned by tag: checkout@v7 `:30`, setup-dotnet@v4 `:35`, upload-artifact@v7 `:82-100`. The header (`:1-3`) says SignPath will sign; there is no signing step yet.
- **Why:** a changed package or moved tag changes what gets built and signed. It matters only once signing is added; Actions is off for now (`:12-14`).
- **Fix:** pin the NSIS version and the actions by commit SHA when the signing step is added.
**Effort:** small. **Recommendation:** Later (do it together with the signing step).
**Answer (the owner, 17 Dec 2026):** Later.

### 3421. Installer deletes a folder named in the registry with only "Roda.exe exists" as a guard (18.16)
- **What:** `Installer/Roda.nsi:169-173` runs `RMDir /r "$OldDir"` when `FileExists "$OldDir\Roda.exe"`. `$OldDir` is read from HKCU at `:213`; `$INSTDIR` is overwritten at `:96`. `un.RemoveFolder` states that `RMDir /r` follows junctions. The uninstaller part (`:416-419`) does not read `Install_Dir`, so the "tampered Install_Dir" worry does not apply there; only its comment at `:416` is stale.
- **Why:** a stale or odd registry value pointing at a folder that holds a file named `Roda.exe` (a downloaded copy in Documents) gets the whole folder deleted on the next update. Anything that can write HKCU can already delete your files, so this is a safety net, not a hole.
- **Fix:** require the leaf folder to be `System` or `Roda`, or the old default path. `un.RemoveFolder` cannot be called from the installer (un. functions are uninstaller-only), so do not switch to it without a copy. Fix the stale comment at `:416`.
**Effort:** small. **Recommendation:** Yes (cheap guard on a recursive delete).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3422. install.sh: unpinned download installed as root, temp file left behind (18.17)
- **What:** `dev/linux-test-game/install.sh:14` takes `HERE` from `BASH_SOURCE[0]`, `:15` points the download at `main`, `:37-41` downloads, `:50` runs `sudo install`. `README.md:21` pipes the script to bash. The `mktemp` file at `:39` is never removed.
- **Why:** a changed file on `main`, or a `roda-test-game.py` in the folder the user runs it from, ends up as root-owned code in `/usr/local/bin`. (Whether a piped run even gets that far is in the run card for 18.17.)
- **Fix:** take the local file only when `[ -f "${BASH_SOURCE[0]:-}" ]`; remove the temp file; pinning to a tag with a checksum is a policy choice.
**Effort:** small. **Recommendation:** Later (test-game helper, narrow case).
**Answer (the owner, 17 Dec 2026):** Later.


## 2. Data that can be lost

### 3423. A broken or briefly locked machines.json is replaced by an empty list on the next save (14.1)
- **What:** `src/Roda.Machines/MachinesStore.cs:79-108` `Load` has one `catch { }` that returns `new MachinesData()`. The comment at `:105` says the file "is kept as it is" and "the next save replaces it". `Update` (`:126-144`) writes `machines.json.new` and `File.Move(temp, _file, true)` over it. No backup. The catch also covers IO errors from `File.ReadAllText` (antivirus, sync tool). Test `MachinesTests.cs:404-414` asserts only that the result is empty.
- **Why:** if the read fails once at start, `Data` is empty and the first change (a tag, a pin, a learned MAC, `NoteDockerDesktop` on the first refresh) saves it. Every saved remote computer, tag, Roda name, gateway, default program and QEMU folder is gone.
- **Fix:** on a parse failure, copy the file to `machines.json.bad` before returning empty data. For an IO error do not fall back to an empty list that can be saved: retry once, or leave `Data` empty and refuse to save until a good read. Extend `BrokenFileStartsEmpty` to assert the `.bad` copy exists.
**Effort:** small. **Recommendation:** Yes (silent loss of all saved machines).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3424. An update can leave a part's folder half replaced, with the new copy deleted (03.2)
- **What:** `PartState.cs:224-228` deletes every entry of `target` except the `.new-` folder, then `229-233` moves the new ones in. If a move throws in between, the folder is half empty and the `finally` (`235-238`) deletes the only new copy. The caller `SpokeManager.cs:245` catches only IO and unauthorized errors and returns the message. The doc comment (`209-211`) promises the folder untouched only for the missing-file and `vet` cases.
- **Why:** a running exe cannot be deleted on Windows, so a locked file is realistic. The part is then broken with no old and no new copy. Anything the user kept in the part's folder is deleted on every update (part data has its own folder, `SpokeList.cs:197, 216`, which softens it). Not run.
- **Fix:** move the old entries into a `.old-` folder first and delete it only after the moves worked; on any exception move them back. Or refuse when the check file's exe is running.
**Effort:** medium. **Recommendation:** Yes (a failed update must not destroy the installed part).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3425. An unreadable part record is treated as empty, and the next save overwrites it (03.3)
- **What:** `PartState.cs:179-195` caches an empty dictionary when the read fails (line 182, before the `try`). `Set` (`171-177`) then writes that dictionary plus one part with `AtomicFile.WriteAllText`, which keeps only one `.bak` (`AtomicFile.cs:36`).
- **Why:** one read failure (a locked file, a half-written file) and the next install erases the records of every other part.
- **Fix:** do not cache after a failed read (remember the failure and make `Set` throw or re-read first); on a JSON error rename the bad file to `.bad` before writing a new one.
**Effort:** small. **Recommendation:** Yes (silent loss of all part records).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3426. Opening Settings beside Explorer overwrites the saved desktop background type (05.1)
- **What:** `SettingsUI.xaml.cs:1183-1187` sets `SelectedItem` in the not-shell branch. The handler at `1234-1242` writes `_settings.DesktopBackgroundType = item.Name`, wired at `SettingsUI.xaml:725`. Line 823 also calls it directly (only rewrites the same value in shell mode).
- **Why:** merely opening Settings while Roda is not the shell replaces the saved value with whatever the list shows.
- **Fix:** show the item without saving (a `_loadingBackground` flag around the assignment, returning early in the handler, as `_loadingThemes` does for the theme list). Dropping the direct call at line 823 is optional.
**Effort:** small. **Recommendation:** Yes (a setting changed by just looking).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3427. Folder move: an unexpected error leaves the PC with no Roda running, and the old System is deleted first (05.15)
- **What:** `RodaFolderHandover.cs:184` runs `Loaded += async (s, e) => await Run();`. `Run` catches only OperationCanceled, IOException and UnauthorizedAccess (`197-209`); the delete block only IO/Unauthorized (`239-251`). `StartRoda` (`145-152`) can throw `Win32Exception`. The helper makes its own bare `new Application` (`141`), so no dispatcher handler exists. The old System is deleted at `241` before `StartRoda` at `249`.
- **Why:** the helper window dies on an error, and after the delete there is no old copy to go back to. The reviewer's fix (take the existing failed path, `GoBack`) is wrong after the delete: `GoBack` (`255-261`) deletes the new copy and starts the old one, which is already gone.
- **Fix:** catch around the whole `Run`; before the delete, show the error and keep both copies; start Roda first and delete the old System afterwards.
**Effort:** small. **Recommendation:** Yes (can leave the user with no working Roda).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3428. Hidden Windows banners are never put back after a crash or restart (12.3)
- **What:** `WindowsToastAlerts.cs:38` builds `ToastBanners`, which loads the note file (`ToastBanners.cs:24-32`). `:41` starts `_bannersHidden` as false, and the restore at `:79` and `:116-120` is only done behind that flag.
- **Why:** With "hide Windows' banner" on, if Roda is killed or crashes the note file survives. At the next start with the option off, nothing restores it. Those apps keep `ShowBanner=0` in Windows, with no banner from Windows and none from Roda. The user's Windows settings stay changed.
- **Fix:** Expose `ToastBanners.AnyChanged` and start with `_bannersHidden = _banners.AnyChanged`. A test needs `AnyChanged` exposed first (12.16).
**Effort:** small. **Recommendation:** Yes (leaves the user's Windows notification settings changed).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3429. The alert's startup turn-off loses the registry value kind and cannot Undo after a restart (12.4)
- **What:** `StartupWatcher.cs:117-140` reads Run values with `GetValue(name)?.ToString()` (expanded). `:196-198` and `:233` write back `REG_SZ` from `entry.Command`. `AlertSources.cs:235-247` keeps the Undo record only in a closure. The older Startup window path keeps the raw value and kind (`StartupTurnOff.cs:84, 87`). Tests (`VigilTests.cs:48`) cover only the file path of `StartupQuarantine`.
- **Why:** Turn off a `REG_EXPAND_SZ` Run value (for example `%ProgramFiles%\x\a.exe`) from the alert and Undo it: it comes back as `REG_SZ` with the path hard-coded, which breaks after a profile or drive change. After a restart the entry cannot be put back from the alert at all.
- **Fix:** Make the alert call `StartupTurnOff.TurnOff`/`Undo` (`StartupList.Match` already builds the needed `StartupListItem`), keep the log, and delete `TryDisable`/`TryUndo`/`StartupQuarantineRecord`.
**Effort:** medium. **Recommendation:** Yes (damages the user's startup entries; also removes a second mechanism).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3430. Saving a QEMU machine can leave it paused, or lose the saved state (14.5)
- **What:** `src/Roda.Machines/Qemu.cs:414` sends `stop`. Only `QmpException` (`:435-442`) and the cancel branch (`:428`) send `cont`. The generic `catch (Exception ex)` (`:443-446`) just returns the message: no `cont`, no cleanup. `QmpClient.Execute` throws `TimeoutException`/`IOException` (`QmpClient.cs:84, 120, 130`), and the receive timeout is the 5 s given to Connect (`Qemu.cs:408`). After `quit` (`:433`) the code waits 30 s (`:452`, `WaitForExit` at `:472-483` returns silently on timeout or `pid <= 0`), then `File.Move(part, saved.state)` (`:455`) fails if QEMU still holds the file; the catch returns and `.part` stays.
- **Why:** (a) a QMP timeout during a long save leaves the guest paused with a partial file on disk. (b) A big machine whose QEMU needs more than 30 s to close the file: `quit` was sent, the running state is gone, `saved.state` is never made, the next start boots fresh and unsaved guest work is lost. You were told "Could not save". How long QEMU takes to close the file was not seen.
- **Fix:** in the generic catch do what the `QmpException` branch does (send `cont` when it was running, delete `.part` and `saved.json`). Before `quit`, make the move a retry loop of about 2 minutes (or wait for the process with the real limit) and report only when the file is in place.
**Effort:** medium. **Recommendation:** Yes (guest work can be lost).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3431. The task file is written in place, not atomically (16.3)
- **What:** `src/Roda.Clock/TaskStore.cs:211` `File.WriteAllText(FilePath, ...)` truncates and rewrites `tasks.md`, which other programs and synced folders may edit. A missing file reads as an empty list (`:173`, `:198-200`); the test at `ClockTaskTests.cs:456-460` asserts that on purpose.
- **Why:** a crash, power loss or a sync client reading mid-write leaves a truncated or empty `tasks.md`, which Roda then reads as the list. An editor that saves by delete-then-rename leaves a gap where `Add` (`:70-76`) reads an empty list and writes only the new task over the real file (that part is low-medium).
- **Fix:** write `tasks.md.tmp` in the same folder, then `File.Replace` or `File.Move(overwrite)`. For the gap, retry once after a short wait when the file vanished while `_onDisk != null`.
**Effort:** medium. **Recommendation:** Yes (your task list is the data).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3432. Clipboard history is cut to one row when history.csv cannot be read at start (17.1)
- **What:** `src/Roda.Clipboard/ClipboardHistoryStore.cs:85-94` `Load` leaves `_entries` empty when the primary file cannot be read and there is no `.bak`; the read error is swallowed at `:499-503`. `AddOrBump` then calls `SaveLocked` (`:228`), which writes one row. `File.Replace(Temp, Csv, Backup)` (`:604`) moves the unreadable old file to `.bak` on the first save, so it can be put back by hand until the second save overwrites it. Test gap: `ClipboardHistoryStoreTests.cs:221` covers only the backup case.
- **Why:** a file locked by antivirus or an indexer at start turns 30 days of history into one row on the first copy.
- **Fix:** on a read failure rename the unreadable file to `history.csv.corrupt`, or skip saving after a failed load. Add a test for "primary unreadable, no backup".
**Effort:** small. **Recommendation:** Yes (history lost on the first copy).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3433. AtomicFile fallback can lose the new content (01.20)
- **What:** `AtomicFile.cs:34-43`: if `File.Replace` fails after it moved the old file to `.bak`, the catch runs `File.Copy(path, bak, true)` where `path` no longer exists, and the outer catch (`45-49`) deletes `tmp`, the only copy of the new content. Error 1177 semantics come from the Win32 docs as remembered, not from the repo; the trigger is rare.
- **Why:** rarely, the settings file is missing and the new content is gone; the old one exists only as `.bak`.
- **Fix:** in the fallback restore from `.bak` if `path` is missing and do not delete `tmp` in that case.
**Effort:** small. **Recommendation:** Yes (settings are involved; fix is small).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3434. State files are written in place; a bad file silently drops the undo history (12.14)
- **What:** `StartupTurnOff.cs:43-48, 58`, `StartupList.cs:56-60, 95` and `ToastBanners.cs:30-31, 68` use `WriteAllText` directly, and a `JsonException` on read gives an empty list. `ToastHistoryFile.cs:57` was not read.
- **Why:** A crash or power cut while turning something off can cut the file. The next read returns an empty list, so every earlier undo entry is lost without a word. For `ToastBanners` this feeds 12.3.
- **Fix:** Write to `path + ".tmp"` and `File.Replace`/`Move` with overwrite. Keep a bad file as `.bad` instead of overwriting it.
**Effort:** small. **Recommendation:** Yes (cheap protection for the undo history).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3435. Removing a saved gateway asks nothing and silently unlinks computers (08.8)
- **What:** `RemoteExtrasDialogs.cs:217` `removeBtn.Click += RemoveSelected`, and `:297-309` remove the gateway and null `GatewayId` and `WakeRelayGatewayId` on the computers with no question.
- **Why:** A mis-click removes a saved RD Gateway. Every computer that used it now connects without it. RDP to a host only reachable through the gateway then fails with no hint why.
- **Fix:** Ask first when any computer uses the gateway, naming how many.
**Effort:** small. **Recommendation:** Yes (silent loss of saved settings).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3436. Program lists and your hand-moves are written without the atomic helper (15.8)
- **What:** `src/Roda.AppGrabber/ProgramSorter.cs:136` `File.WriteAllLines` (after `CreateDirectory`; the catch at `:138-141` only logs) is used for `programs-moved.txt`, `-used`, `-top`, `-kept`, `-left-out`. `CategoryList.cs:244` writes through `AtomicFile.Write(ConfigFile, tmp => ...)`.
- **Why:** a crash or power loss mid-write truncates `programs-moved.txt`, and your hand moves ("never undone") are lost.
- **Fix:** `AtomicFile.Write(file, tmp => File.WriteAllLines(tmp, lines))`, same shape as `CategoryList.cs:244`.
**Effort:** small. **Recommendation:** Yes (one line, same helper already exists).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.

### 3437. Folder move: DeleteTree and Measure follow junctions (15.2, junction part)
- **What:** `src/Roda.Places/RodaFolderMove.cs` `DeleteTree` (`:314-319`) uses `EnumerateFiles`/`EnumerateDirectories` with no reparse-point check, and `Measure` (`:123-128`) does the same.
- **Why:** if a junction sits inside the Roda folder, deleting the old folder after a move would delete the contents of the junction's target. It needs a junction inside the Roda folder, which is unusual.
- **Fix:** do not follow reparse points in `Measure`, `CopyTree` and `DeleteTree`; delete the link only.
**Effort:** medium. **Recommendation:** Yes (a delete that follows links is a data-loss trap; rare, but the fix is plain).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 2 (data loss), branch claude/review-b2-dataloss.


## 3. Crashes, freezes and leaks

### 3438. "Turn off" and "Undo" as administrator freeze the UI thread, and the watchdog can then kill Roda (06.2)
- **What:** `StartupWindow.xaml.cs:167-177` calls `StartupAdminLauncher.Run(job)` directly, from `TurnOffSelected` (234) and `UndoSelected` (248), on the UI thread. `StartupAdminLauncher.cs:31` says "call it off the UI thread" and `48-49` does `WaitForExit`. `ReadAsAdministrator` (`157-165`) already uses `Task.Run`. `Watchdog.cs:308-319` ends Roda with `ExitCodes.Hung` when `HangWatch.IsHung`; `HangWatch.cs:8-9` `SilentLimitMs = 20_000`, `GraceMs = 60_000`.
- **Why:** while the user reads the UAC prompt the whole shell is frozen (bar, desktop, window bar). If the prompt stays open over 20 s the watchdog can terminate Roda, and the turn-off the user just approved may be half done. The kill was not run, only read.
- **Fix:** make `AskAndRunAsAdministrator` async: ask on the UI thread, `await Task.Run(() => StartupAdminLauncher.Run(job))`, then update `_log`, `_message` and call `Reload()` after the await, the same shape as `ReadAsAdministrator`.
**Effort:** small. **Recommendation:** Yes (a frozen shell and a possible kill from one UAC prompt).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3439. Garrio client: one exception in the read loop ends the connection for good (01.1)
- **What:** `GarrioClient.cs:277-303` `Serve` catches only IOException, ObjectDisposedException and OperationCanceledException; `Dispatch` (`305-322`) only JsonException; `Run` (`188-204`) has no catch and `_state` is never reset. The only reachable thrower is `WindowsCredentials.Read` (`WindowsCredentials.cs:48-55`, `Win32Exception` for any error but 1168) via `OpenHistory` (`GarrioClient.cs:103-109`). The one `EventReceived` subscriber (`SomeRoomHost.cs:46-50`) only clones and calls `OnUi(...)`, so a throwing subscriber is not a trigger. The reviewer's cite `WindowsCredentials.cs:247-254` is wrong, the throw is at line 54.
- **Why:** if Credential Manager returns an error, the exception leaves `Serve` and `Run`, the task faults unobserved, `_state` stays Connected, every `Send` returns false, and the room looks connected but is dead until Roda restarts.
- **Fix:** catch in `Dispatch`/`Serve`, log it and keep reading; reset the state if the loop ever exits abnormally.
**Effort:** small. **Recommendation:** Yes (silent dead connection; small catch).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3440. Clipboard history paste can freeze the UI for 2 seconds (09.2)
- **What:** `WindowsClipboardWriter.cs:24` does `Semaphore.Wait(2000)` on the UI thread (its doc line 18 says so). `WindowsClipboardMonitor.cs:103-123` holds the same semaphore across `await _dispatcher.InvokeAsync(...)`. `RestoreEntry` (`ClipboardService.cs:165-167`) is called from `ActivateEntry` (`ClipboardPopupWindow.xaml.cs:372`). Not run.
- **Why:** The user picks a history entry just after something was copied. The UI thread waits on the semaphore, the monitor's queued UI job cannot run, and after 2 s the write fails with "Clipboard busy". Narrow window, but the freeze is on the shell thread.
- **Fix:** Make `WriteEntry` async and use `WaitAsync`, or have the monitor release the semaphore before `InvokeAsync` (hold it only around the native part).
**Effort:** medium. **Recommendation:** Yes (UI freeze on a common action, if rare).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3441. NetworkService opens a new Wi-Fi handle after Dispose (10.1)
- **What:** `NetworkService.cs:447` `if (_handle != IntPtr.Zero) return true;` is the only test in `EnsureOpen`. `Dispose` (1132-1148) zeroes `_handle` and there is no `_disposed` flag. Callers run in `Task.Run` (`NetworkMenu.xaml.cs:100-103`), and `Refresh` holds the service it captured before `Unloaded` disposes it (59-71). The later `_handle == IntPtr.Zero` checks (577, 682, 729) come after `EnsureOpen`.
- **Why:** A call that starts after Dispose reopens the handle and registers `_callback` again. The handle leak is certain. A crash from the delegate being collected is a possibility the verifier did not show.
- **Fix:** Add a `volatile bool _disposed` set in `Dispose`. At the top of `EnsureOpen`: `if (_disposed) { _openMessage = "Wi-Fi was closed."; return false; }`.
**Effort:** small. **Recommendation:** Yes (certain leak, one guard).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3442. An SSH tunnel is left running when Remote Desktop falls back to mstsc (14.3)
- **What:** `src/Roda.Machines/MachinesService.cs:783` opens the tunnel; only the Quadrum exit callback (`:808`) disposes it on the RDP path. When `preferMstsc` (`:793-798`) is set, Quadrum is missing (`exe == null`), `RdpFile` is set, or `StartRdpSession` returns false, line `:822` calls `Remote.ConnectRdp(..., "127.0.0.1:port")` and returns with `tunnel` never disposed. The VNC and Quadrum-host paths do dispose (`:759/765/864/870`). That nothing kills `ssh.exe` when Roda exits was not checked.
- **Why:** every mstsc connection through a jump host leaves a minimised `ssh.exe` holding the forwarded port. Connecting again opens a second one. They grow until logoff.
- **Fix:** keep the tunnel and dispose it when mstsc ends (`ConnectRdp` returns void today; return the `Process`), or track open tunnels in the service and dispose them in `MachinesService.Dispose`.
**Effort:** medium. **Recommendation:** Yes (a process and port leak per connection).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3443. Placing windows of other programs can freeze Roda's UI thread (13.5)
- **What:** no `SWP_ASYNCWINDOWPOS` (`0x4000`) in the project (grep). `SetWindowPos` on other programs' windows is called from the UI thread at `WinApi.cs:180`, `FeatureDesktopHost.cs:878-879`, `Frames.cs:44-45, 70-71`. `_safetyScan` is a `DispatcherTimer` every 3 s (`FeatureDesktopHost.cs:99`) that calls `ArrangeAll` (`:821`), but `PlaceAll` calls `Place` only when the layout changed or the window is off by more than 4 px (`Placing.cs:53-55`), and `SafetyScan` returns early with no feature screen (`:812`).
- **Why:** a hung program on a feature screen (a game loading, "not responding") can block the UI thread, which is also the menu bar and window bar. Windows' behaviour (SetWindowPos waits on the target) was not run.
- **Fix:** the plain "add the flag everywhere" fix is unsafe: `Place` is followed at once by `ClipTop`, which reads `VisibleRect` (`Placing.cs:60-61`) and would read a stale rectangle, and `TakeFrames` changes style with `SetWindowLongPtr` (`Frames.cs:44, 70`), which the flag does not cover. Use async only where nothing reads the result straight after, or move the whole placement off the UI thread.
**Effort:** large. **Recommendation:** Later (real risk, but a careful change and not reproduced).
**Answer (the owner, 17 Dec 2026):** Later.

### 3444. Calculator: deep input can overflow the stack, and a date reads as a sum (01.22)
- **What:** `Calculator.cs:150-164` recurses once per `-`, `(` or `^` with no depth limit. `LooksLikeSum` (`66-79`) treats an operator after position 0 as a sum, so `2024-05` is answered as `2019`. Stack depth not measured.
- **Why:** pasting tens of thousands of `(` into the search box could end Roda with an uncatchable stack overflow; a search for a dated file or part number shows a bogus answer row.
- **Fix:** stop at a nesting depth of about 200; do not treat date-shaped input (leading zeros, no spaces) as a sum.
**Effort:** small. **Recommendation:** Yes (a crash from a paste box).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3445. StacksManager: two leaks, an early-use trap and an unclosed reader (03.8, 03.9, 03.10)
- **What:** (03.8) `StacksManager.cs:204-209` clears the list without `Dispose()` and `344-354` does `RemoveAt` without dispose; `RemoveStackCommand.cs:40` uses this overload, while the other overload (`338-342`, used at `StacksContainer.xaml.cs:35`) disposes. Whether `ShellFolder.Dispose` closes the watcher is in ManagedShell, not read. (03.9) `26-27` and `59` take `Application.Current.Dispatcher` in a static singleton; it only matters if touched before the Application exists, and the verifier found no such caller. (03.10) `381-391`: `reader.Close()` runs only after a successful `Deserialize`.
- **Why:** leaked folder watchers over a long session; an unclosed file handle after a bad stacks file.
- **Fix:** dispose each item before `Clear()`/`RemoveAt`; `using var reader`; make `Instance` lazy only if a caller can come early.
**Effort:** small. **Recommendation:** Yes (03.8 and 03.10 are clear; 03.9 only if cheap).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3446. PanelColumn.Fit adds Opened/Closed handlers on every context menu opening (03.7)
- **What:** `PanelColumn.cs:57-65` adds the handlers each call; `PanelWindow.Rail.cs:211-214` calls it on every `ContextMenuOpening`. Other callers of the overload (`BarObjectUi.cs:142`, `PanelWindow.Rail.cs:338, 368`) were not checked for call count.
- **Why:** the handlers pile up on a menu and each open runs all of them.
- **Fix:** make `Fit` idempotent per menu (a `ConditionalWeakTable`, as `FlatMenuButton.cs:26` does) or wire once where the menu is made.
**Effort:** small. **Recommendation:** Yes (growing leak, small fix).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3447. BoxedMenuPanel keeps stale layout state (02.4)
- **What:** `MenuBoxes.cs:302` `_first` is set at 575 and never pruned; `_boxViews.Clear()` only in `PlaceColumns:494`; `ArrangeOverride:211-217` and `Place:224-227` do not clear it. Part (b), old scroll thumbs after a layout-mode change, is theoretical (no caller changes `Columns` at run time).
- **Why:** a menu whose lines are rebuilt (Files, Settings search results) adds keys on every rebuild and keeps old menu items alive; slow growth over a long session.
- **Fix:** in `PlaceColumns` drop `_first` entries whose key is not in the current boxes; clear `_boxViews` and `_columnOf` in `Place` and in the `!InBoxes` branch.
**Effort:** small. **Recommendation:** Yes (small leak fix).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3448. UpdateLook: `async void Due()` has no catch around the Roda check (06.14)
- **What:** `UpdateLook.cs:35-40` is `async void` with no try/catch. The verifier traced the callees: `ReleaseFetch.LatestAsync` (`ReleaseFetch.cs:43-72`) catches HttpRequest, TaskCanceled and IO; `ReleaseRules.Parse` (`Releases.cs:73-85`) catches `JsonException`; `UpdateRules.FromRelease` (`111-127`) only reads fields. No concrete trigger found.
- **Why:** an unhandled exception on a timer thread would end Roda, but nothing shown can throw today.
- **Fix:** a try/catch in `Due` is cheap, but the repo rule is against catches for cases that cannot happen.
**Effort:** small. **Recommendation:** No (no trigger found; add it if one appears).
**Answer (the owner, 17 Dec 2026):** No.

### 3449. Screen grab service can hit a null after Stop (10.10)
- **What:** The lambda at `ScreenGrabService.cs:49` reads `_settings`; `Stop` (66-73) nulls it. `Recover` (39) is `Stop(); Start(settings)`, which sets it again at once, so Recover leaves only a tiny window. A real null reference needs `Stop` alone (the part switched off, `Part.Stop = Stop`, line 38) while a grab is open. Not run.
- **Why:** Switch the part off while a grab window is open: when the grab finishes and reports its folder, it throws `NullReferenceException`.
- **Fix:** Capture `settings` in a local for the lambda.
**Effort:** small. **Recommendation:** Yes (one-line capture).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3450. async void and unguarded launches go to the crash handler (07.6, 12.2)
- **What:** `FindDuplicates.cs:25` is `async void`; `:33` and `:80` call `HostControl.OpenDuplicates` with no catch, while `FilesMenu.cs:440-444` wraps `HostControl.OpenWindow` in try. `FreeSpaceWindow.cs:136` calls `ShowFree()` before the `try` at 137, and `ShowFree` (256-261) builds a `DriveInfo` that can throw for a drive that went away. `WindowsToastAlerts.cs:49, 71` are `async void` and an async lambda; `Poll` catches only COM, IO and UnauthorizedAccess (:122) and `Read` dereferences `n.Notification.Visual` and `n.AppInfo` unguarded (:131-136).
- **Why:** An exception lands in the dispatcher handler (`RodaApplication.xaml.cs:473-488`), which writes a crash note instead of a plain "could not start" line. For the toast poll, what WinRT throws for an odd toast was not shown, so the trigger is unproven. `HostControl` is in Indago.Engine, outside this repo, so whether `OpenDuplicates` throws cannot be shown here.
- **Fix:** Move `ShowFree()` into the `try`; wrap the two `OpenDuplicates` calls as `FilesMenu.Find` does. Add one `catch (Exception)` at the boundary of `Poll` (log the type only) and read each toast in its own try.
**Effort:** small. **Recommendation:** Yes (cheap guards at the entry points).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3451. AUDIO_VOLUME_NOTIFICATION_DATA is declared 8 bytes too large (09.13)
- **What:** `CoreAudioInterop.cs:76-83` declares `Guid`, `int`, `float`, `uint`, then `IntPtr afChannelVolumes`. The SDK field is `float[1]` after offset 28, 32 bytes in all (the verifier's knowledge of `endpointvolume.h`, not the repo). The managed layout puts the `IntPtr` at offset 32, size 40. `AudioService.cs:108` `Marshal.PtrToStructure` reads it.
- **Why:** A read of up to 8 bytes past the buffer inside a COM callback on a Windows thread. Normally harmless; it is still an out-of-bounds read.
- **Fix:** Read the fields by offset (`Marshal.ReadInt32`/`ReadSingle`/`PtrToStructure<Guid>` at 0, 16, 20), or declare `float afChannelVolumes` and read only that.
**Effort:** small. **Recommendation:** Yes (small and removes undefined behaviour).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3452. ReadTimeStatus can leave a stuck w32tm and a blocked thread (11.8)
- **What:** `ActionCentreHost.Clock.cs:331-332` does `ReadToEnd()` and only then `WaitForExit(5000)`, with no `Kill`. `CheckTimeSyncCore` (189) awaits it.
- **Why:** A hung `w32tm` that keeps stdout open blocks one pool thread and leaves a process per 6-hour check. The time check then waits without limit. Rare.
- **Fix:** `p.WaitForExit(5000)` first with `ReadToEndAsync`, and `p.Kill()` on time-out.
**Effort:** small. **Recommendation:** Yes (small and removes an unbounded wait).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3453. Process objects are not disposed (07.17)
- **What:** `AndroidRoomService.cs:321-329` `FindProcess` returns inside the loop, leaving later `Process` objects undisposed. `FrontProgramMenu.cs:31` uses `Process.GetCurrentProcess().Id` (leaks a `Process`; `Environment.ProcessId` is used elsewhere). `AndroidRoomService.cs:197` disposes only on the happy path. `FreeSpaceWindow.cs:434` has no dispose for `p`. Same pattern: `Clipboard/ForegroundWindowTracker.cs:18` (09 nit, confirmed).
- **Why:** Handle growth on repeated refreshes. Small.
- **Fix:** Dispose in `finally`; use `Environment.ProcessId`.
**Effort:** small. **Recommendation:** Yes (small leaks, mechanical fix).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3454. Terminal tab-row search runs on the UI thread, and a failed result is cached for good (13.6)
- **What:** `WinApi.cs:133-149` `TabRowCut` does `FindFirst(TreeScope.Descendants ...)`, a cross-process UI Automation search. `Frames.cs:34-38` calls it on the UI thread once per window and stores the result, including 0, so `ContainsKey` (`:34`) is never false again for that window.
- **Why:** a busy Terminal can stall Roda's UI for the length of the call; a Terminal that was slow to build its tab row at that moment is never clipped.
- **Fix:** run it off the UI thread and retry a few scans while the result is 0.
**Effort:** medium. **Recommendation:** Later (low effect; do with 13.5 if that moves placement off the UI thread).
**Answer (the owner, 17 Dec 2026):** Later.

### 3455. Child-process reads wait for the pipe before the timeout starts (14.8)
- **What:** `src/Roda.Machines/WakeOnLan.cs:200-201` `ReadToEnd()` then `WaitForExit(12000)` (stdout is redirected at `:191` and never read); `IncomingSessions.cs:410-411` the same with 8000. `Terminal.RunCore` (`Launchers.cs:111-113`) does it right (async reads, then `WaitForExit`). The NewMachine part of the original finding is wrong: that is `qemu-img convert` of a whole disk where an unbounded wait is deliberate.
- **Why:** an ssh relay that connects and then hangs keeps the Wake task and its thread forever, and you get no "timed out" message.
- **Fix:** read asynchronously first, then `WaitForExit(timeout)`, or reuse `Terminal.RunForError`.
**Effort:** small. **Recommendation:** Yes (hang with no message).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.

### 3456. A damaged tick value in the clock settings file crashes action centre start (16.14)
- **What:** `src/Roda.Clock/ClockTimers.cs:340-343` and `:348-350` `long.TryParse` then `new DateTime(ticks, DateTimeKind.Utc)`, which throws for negative or too-large ticks. The only non-test caller, `ActionCentreHost.Clock.cs:25`, has no try. The method otherwise skips bad lines (a test covers "rubbish").
- **Why:** a hand-edited or damaged settings line crashes the action centre at start.
- **Fix:** check `0 <= ticks <= DateTime.MaxValue.Ticks` before constructing; add a test line with a negative tick.
**Effort:** small. **Recommendation:** Yes (settings file is a boundary).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 3 (crashes), branch claude/review-b3-crashes.


## 4. The common button and icon standard

### 3457. A foldable box heading in Settings can only be used with the mouse (02.2)
- **What:** `MenuBoxes.cs:389-409` hands the mouse-up to the heading; `OnColumnKeys` (`605-640`) only takes `MenuItem`s. The heading template (`Default.xaml:1638-1669`, `Cursor=Hand` at 1683-1685) has no hover, pressed or focus trigger. `SettingsMenu.cs:313-329` sets only a tooltip, no `AutomationProperties.Name`. The only other way to fold is the dev-channel `settingsmenu fold` (`SettingsMenu.cs:738`).
- **Why:** keyboard and screen-reader users cannot fold or unfold a Settings box. Rule broken: design.md section 6 row "Keyboard focus" (names Settings controls); section 12 point 6 and section 9 speak of buttons, so the heading counts only if read as a button.
- **Fix:** make the heading a focusable button-style row using the shared state keys with a name such as "Fold {title}", or at least add it to the key walk with Enter/Space and a focus frame.
**Effort:** medium. **Recommendation:** Yes (keyboard focus row is a firm rule).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3458. RodaButtonStyle: no "pushed in" press, and two dialog button styles (06.3, 06.15)
- **What:** `Default.xaml:2580-2650` `RodaButtonStyle` has triggers IsEnabled, IsMouseOver, IsPressed, IsDefault, no `IsKeyboardFocused`; pressed uses the flat `DialogButtonPressedBackground`. There is no `FocusVisualStyle` setter, so WPF's default dotted rectangle is still drawn (do not say it "shows nothing"). Users: `Welcome.xaml:58,124,126`, `WhatIsWhere.xaml:33`, `SomeWindow.xaml.cs:69`, `StartupWindow.xaml.cs:71`, `BoardWindow.xaml.cs:80` (not listed by the reviewer), `HistoryKeyWindow.cs:76`, and `RodaMessage.xaml` via `RodaMessageButton`. 06.15: `Welcome.xaml.cs:122` builds the "Get Roda's wallpapers" button with `new Button { ... }` and no Style; the only implicit Button style on that path is inside `RodaDialogWindow`'s resources (`Default.xaml:755`), which Welcome does not use.
- **Why:** rule: design.md section 6 says pressed is "Pushed in ... and dialogs", so the press gap is a real break. The keyboard row names Settings controls, not dialogs, so that part is weaker. The Welcome page, the SoMe window, the Startup list and Roda message boxes look different from Settings' buttons, and one Welcome button looks different from the rest.
- **Fix:** one dialog button style. Base `RodaButtonStyle` on the `RodaDialogButton` template (or the other way round), keep `MinWidth/MinHeight`, add the Sunken press and the focus border; delete the other template. Set `Style = (Style)FindResource("RodaButtonStyle")` on the wallpapers button.
**Effort:** medium. **Recommendation:** Yes (confirmed rule break on every dialog).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3459. SoMe window: conversation rows are mouse-only, a dot is colour-only, the Add dialog is bare (06.4)
- **What:** (a) `SomeWindow.xaml.cs:170-181` a conversation row is a `DockPanel` with `Cursor = Hand` and only `MouseLeftButtonUp`: no focus, hover, pressed, Enter/Space or automation name. (b) the account dot (8 px `Ellipse`) is filled with literal brushes (`155-160, 197`) and has no text; but a needing-attention account also shows its error text and a "Try again" button (`160-165`), so only connected-versus-not is colour-only. (c) `Btn("Add", () => { })` plus a second `Click` (`238-247`), no `IsDefault`, a plain `Window` with `MenuBackgroundGradient`; Enter does not submit.
- **Why:** SoMe cannot be used from the keyboard or a screen reader. Rules: design.md section 6 (states, keyboard), section 11 (list rows are `AccessibleBorder`), section 12 point 6, and section 5 (no literal colour).
- **Fix:** make the row a focusable item using the shared row style; add a tooltip or name to the dot and take its colours from theme keys; open the Add dialog in the same Deco frame or via `RodaMessage` with Enter as default.
**Effort:** medium. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 4, branch claude/review-b4-buttons: the conversation rows, the status dot and the Add dialog's Enter key; the Add dialog is still a plain window, not the Deco frame.

### 3460. Mouse-only "buttons" built from Border, Grid and TextBlock in Settings (05.4)
- **What:** `SettingsUI.xaml.cs:677-689` (a `Border` card, `MouseLeftButtonUp`, Cursor Hand); `SettingsMenuBarPanels.cs:235-254` (`Grid`, `MouseLeftButtonUp`); `SettingsMenuBarPanels.cs:~137-145` and `HistoryKeyWindow.cs:~137-144` (underlined `TextBlock` links).
- **Why:** rule: design.md section 12 point 6 ("a visible button for every action", name for a screen reader). No keyboard, no name.
- **Fix:** make them `Button`s (or `RadioButton`s for the three-way start pick) with the shared style, `AutomationProperties.Name`, and the selected state as `RodaAccent` border; use `Hyperlink` inlines for the two text links as `SettingsSpokesPanel` does.
**Effort:** medium. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 4, branch claude/review-b4-buttons: the start cards, the screen pictures and the two text links now take Tab, Enter and Space and have names; they are not yet real Button or RadioButton controls.

### 3461. Desktop button: arrows, dots and name pill are mouse-only (07.2)
- **What:** The pill (`src/Roda.MenuBar/DesktopMenu.cs:119-137`) is a `DecoBorder` with `Clickable` and no focus. The dots (174-189) have their own MouseEnter/Leave, the arrows (191-223) use opacity 0.85/1 and 0.25 when disabled (203), and clicks are on mouse-up only (226-235). The window menu opens only from `_front.OpenMenu(pill)` (135); no other caller in the bar. Names are set on Borders (134, 182, 208), but a Border has no Invoke pattern.
- **Why:** The front program's window menu (minimise, maximise, move to screen or desktop, close) cannot be reached by keyboard or Narrator. Breaks design.md section 6 (Disabled is 0.45, hover, pressed, focus; 3283A, 3285A) and section 12 points 5 and 6.
- **Fix:** Make each part a focusable element drawn through `IconFrame` (or at least `MakeFocusable` plus the `RodaIcon*` keys), raise Invoke on Enter and Space, and use 0.45 for disabled.
**Effort:** medium. **Recommendation:** Yes (confirmed standard break, no keyboard route to the window menu).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3462. Machines panel and Files menu buttons are hand-made Border pills (07.3, 07.4)
- **What:** `MachinesPanel.cs:185-191` `ModeButton` and `:206-216` `Pill` are `DecoBorder` with `Click()` on mouse-up only (220-224). A literal blue `Color.FromRgb(0x2F,0x7F,0xED)` is used at 198, 266 and (alpha) 569, and the Edit toggle is drawn as a coloured button (260-276). There is no `Focusable` or tab stop in the file. `FilesMenu.cs:406-438` `TopButton` ("This PC", "Android storage") is a `DecoBorder` with its own hover (415-430), mouse-up click (431-436), no name and no pressed state; the line around it is `Focusable = false` (397). Lines 801-815 and 588-591 of the Machines file were not opened by the verifier.
- **Why:** Tab never reaches these buttons; the only keyboard route in the Machines panel is Enter in the search box. A Narrator user cannot press them. The blue ignores the theme. Breaks design.md section 5 (colours from theme keys, line 250), section 6 and section 12 points 5 and 6.
- **Fix:** One shared pill style (focusable, Invoke, `RodaIcon*`/`MenuHeaderButton*` states, accent from `RodaAccent`) and a `RodaSwitch` for Edit. This also folds the five copies of the pill code. For the Files menu a real named `Button`.
**Effort:** medium. **Recommendation:** Yes (confirmed standard break in two menus).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3463. Programs menu buttons: press-only, no focus or pressed look, literal colours, hover on disabled (08.2, 08.3, 08.13)
- **What:** `ProgramsMenu.xaml:197-199` (take-off), `347-348` (bin), `692-694`, `716-717`, `744-745` use `PreviewMouseLeftButtonDown` with no `Click`; `ProgramsMenu.Install.cs:38-53` `OnPress` sets `e.Handled = true`. `ViewButton` sets `Focusable=False` (639). `BarButton` and `BarToggle` (404-453) have no focus or pressed trigger; the bin button has only a tooltip (348). Literal colours remain: `#FF2F7FED` (27, 251, 334), `#FFE0473C` (96, 99, 179), `#3DDC84` (234, 300), `#552F7FED`/`#332F7FED` (219, 331, 477), `White` (64, 180, 372, 684). The hover trigger comes first and the disabled trigger only sets `Opacity` (416-421, 439-448), so the accent border shows under the pointer on a disabled button.
- **Why:** A keyboard or Narrator user can open the Programs menu and search, but cannot start Install, press Done, switch Groups/A to Z, take a tile off the top, or mark a program for uninstall. Corrected by the verifier: the bar buttons do read theme keys (`RodaBarLine`, `RodaBarRise`, `RodaBarText`, `RodaAccent`); only the accents above are literal. The inline Install template (695-710) already has `IsKeyboardFocused`. Keyboard behaviour inside an open menu was not run.
- **Fix:** Give each control a `Click` that calls the same action (keep the press handler for the mouse, since the MenuItem eats the click) and make them focusable. Drop the inline templates and add focus and pressed triggers once in the shared style. Make the hover a MultiTrigger on `IsMouseOver` and `IsEnabled`. Move only the literal accents to theme keys and name the bin button.
**Effort:** medium. **Recommendation:** Yes (confirmed keyboard gap on the main programs surface).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 4, branch claude/review-b4-buttons: Install, Done, Groups, A to Z, Uninstall, the take-off and the bin button answer the keyboard; bar buttons have pressed and focus looks; blue, red and green accents come from theme keys. The white strokes and the inline take-off and bin templates are unchanged.

### 3464. Settings menu: Home and the heading fold are mouse-only (08.4)
- **What:** `SettingsMenu.cs:368-397` `Word` and `PinButton` are `DecoBorder`s with MouseEnter/MouseLeave, no Click, not focusable, no automation name. Home acts on `MouseLeftButtonUp` (453-460). The heading folds on `PreviewMouseLeftButtonUp` (313-330). `Grey` (616) sets `IsEnabled=false` and opacity on a border that still has its hover handlers.
- **Why:** With the keyboard or a screen reader, Home and folding cannot be used. The pinned buttons repeat lines that are also menu items, so only Home and the fold have no other route. design.md section 6 "takes no hover" is said for rail and menu-bar icons, not for menu buttons, so a greyed pinned button lighting on hover is weaker.
- **Fix:** Give Home and the fold a keyboard route first (a real `Button` or the shared bar button style with Click, `AutomationProperties.Name`, `Focusable`). The pins are secondary.
**Effort:** medium. **Recommendation:** Yes (Home and fold have no other route).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 4, branch claude/review-b4-buttons: Home and the box heading fold are keyboard stops with names. The pinned buttons (the card calls them secondary) are not.

### 3465. Click-only actions on clock text, drawings, tasks and counts (11.4, 12.8)
- **What:** `ClockVisuals.cs:349-356` `Link` is a `TextBlock` with `MouseLeftButtonUp`, no focus or name. `BigClockView.cs:132-138, 157-167` use mouse handlers on a TextBlock and Canvas. `CornerClock.cs:57-68` sits on a no-activate window (`Native.MakeNoActivate`, 54), so keyboard focus is not possible there by design. `BarObjectUi.cs:130-147` is right-click and drag only. In the panel, the task ring (`PanelWindow.Tasks.cs:126-141`) and remove sign (147-164, `Visibility.Hidden` until hover, 150, 163-164) are Borders with mouse-up and no name; editing is by clicking the text (191-195). `PanelWindow.Timers.cs:380, 407-415` and `PanelWindow.Counts.cs:59-61, 68-78`: edit by click, remove only in the right-click menu.
- **Why:** The month and the clock face cannot be changed, and a task, alarm or count cannot be ticked, edited or removed, by keyboard or Narrator. On touch there is no right-click to remove an alarm or count. Corrected by the verifier: the cited design.md:342 ("every borderline action also has a button") is about the screen-edge trigger, so cite section 12 points 6 and 11 (a visible button for every action; a novice can see what can be pressed). The face click was your own request (`BigClockView.cs:153-156`), so add a keyboard route beside it, not instead.
- **Fix:** `Link` becomes a `Button` in a shared flat style (its tooltip becomes its name through `AccessibleNames`). The ring becomes a `ToggleButton` named "Done: <task>"; edit and remove become real buttons (always visible in alarm and count rows). Add a keyboard path for "Move to ..." in `AttachMoving`. Keep the menus as extras.
**Effort:** large. **Recommendation:** Yes (confirmed gap in the status panel; plan it as one piece of work).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 4, branch claude/review-b4-buttons: the clock links, the task ring, the task text and the remove sign take the keyboard. The clock face, alarm and count rows, and the Move-to path are not built.

### 3466. Jobs form text boxes are dark navy in every theme (13.1)
- **What:** `src/Roda.FeatureDesktops/JobsButton.cs:356` `Box()` sets `Background = Frozen(0x14,0x21,0x3F)`; `:357-358` take Foreground and caret from `RodaBarText`. In Metal Light `RodaBarText` is `#FF1D2330` (dark; `Metal Light.xaml:135`). The panel ground is `RodaBarBack` (`:67`). The error colour is a literal at `:312`. Rule broken: docs/design.md section 5, colours come from theme keys.
- **Why:** in Metal Light and Light the New job form (name, prompt, folder, times) is dark text on a dark navy box. Metal Light is your daily theme. Not rendered, so how unreadable it is was not seen.
- **Fix:** Background from the theme's text-box key (the one the Settings controls use), line from `RodaBarLine`, error colour from a theme key.
**Effort:** small. **Recommendation:** Yes (visible in the daily theme).
**Answer (the owner, 17 Dec 2026):** Yes.

### 3467. Jobs list is its own popup, not the flyout template, and its buttons cannot be reached by keyboard (13.2)
- **What:** `JobsButton.cs:26-74` builds its own `Popup` + `Border`, `Width = 540` (`:39`; the flyout template says 380 DIP), its own 250 ms reopen guard (`:79`; shared guard is 300 ms), eight literal brushes (`:28-35`). `Focusable = false` on `_button` (`:37`) and on every `Action` (`:531`). `Action` reuses `FeatureBar.StyleFlat(b)` (`:532`); only the primary fill and border are its own (`:533-535`). Rules: docs/flyout-template.md (3150A-3155A: one `FlyoutFrame`, `FlyoutTitleStrip`, `FlyoutRow`, `FlyoutButton`) and design.md section 6. Note: 3153A is about closing a menu on another icon's click, not this move.
- **Why:** the list does not follow the theme (a dark-blue popup on a light bar), and Allow, Cancel, Run again, New job, Queue job and Yes cannot be reached with the keyboard, including the Allow that starts an agent prompt. Screen-reader names are fine (`AccessibleNames` names a button from its text).
- **Fix:** build on `FlyoutFrame`, `FlyoutRow` and `FlyoutButton`; give the buttons focus. A cheap first step: make the buttons focusable and take the colours from theme keys.
**Effort:** large. **Recommendation:** Later (a gap in a standard that was not yet applied here, not a regression).
**Answer (the owner, 17 Dec 2026):** Later.

### 3468. FlyoutRow has no states, and the doc says it is built (01.4)
- **What:** `FlyoutRow.cs:11-30` is a `StackPanel` of a grid and a line: no hover, press, focus, on, disabled, icon or automation name. The only caller is `BluetoothFlyout.xaml.cs:29,31`, which shows "No device connected" or a device name and a battery percent: nothing to press, and TextBlocks are readable by a screen reader. `flyout-template.md` line 5 lists `FlyoutRow` as built, and lines 46-48 describe the states, so the doc claims more than the code does. Not verified: that Wi-Fi, Volume, Mouse, Keyboard layout and Clipboard draw their own rows.
- **Why:** rule gap: docs/flyout-template.md "Row" (3151A) and design.md section 6. As is, nothing can go wrong for the one caller.
- **Fix:** do not turn the read-only row into a `Button`: Bluetooth's rows have no action. Either give `FlyoutRow` an optional click and the states, or say in the doc that it is the read-only row.
**Effort:** small. **Recommendation:** Yes (fix the doc now; add the states when the first flyout with an action needs it).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3469. IconFrame hosts that are not buttons: names for screen readers (01.5)
- **What:** `IconFrame.cs:89-99` `MakeFocusable` sets Focusable and a KeyDown only; `AccessibleNames.cs:28-29` registers only `ButtonBase` and `MenuItem`. True for `BatteryItem.cs:35-36` (host `_frame` is a plain Border; tooltip is on the UserControl; no AutomationProperties in the file) and for `SystemTrayIcon.xaml.cs:42-43`. Not true for volume: `VolumePanelItem.cs:35,42` sets a name on the UserControl, not on `_hit`; whether Narrator reads it for the focused `_hit` was not run.
- **Why:** the battery and program icons on the menu bar are unnamed for a screen reader. Rule: design.md section 12 point 6 and section 9 ("every button in the bars has a name").
- **Fix:** name the focused host in `MakeFocusable` (take a name argument or copy the tooltip). Volume can come off the list.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3470. Icon frames and the flyout close cross are rounded, not cut (01.6)
- **What:** plain `Border` with `CornerRadius(4)` at `IconFrame.cs:65` (only the `Attach(host, Border)` overload: battery `BatteryItem.cs:35`, volume `VolumePanelItem.cs:37`, program icons) and `Flyout.xaml:16` (close cross). Wrong for the rail buttons: `StripButton` frames (`EdgePanelStyles.xaml:28`) are a `deco:DecoBorder CornerRadius="4"`, which cuts. `FlatMenuButton.cs:90` sets CornerRadius on the template's "Border"; `Default.xaml:876,1250,1772` are DecoBorders (not all menu templates opened).
- **Why:** rule broken: design.md lines 77-84 ("icon buttons take the cut corners like every other box"). The reviewer's "design.md does not say" is wrong, the doc does say it.
- **Fix:** swap the plain `Border`s for `DecoBorder` where listed. No need to ask the owner; the rule is written.
**Effort:** medium. **Recommendation:** Yes (the rule is written).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3471. FlyoutClose and FlyoutButton: missing pressed state, hover on disabled, focus frame after a click (01.7, 01.8)
- **What:** `Flyout.xaml:9-33` (the cross): hover and keyboard focus only; no pressed, no disabled; CornerRadius 4. The "a theme will not restyle it" claim is not a break: `RodaIconHover/Open/FocusLine` are for icons on the rail and menu bar (design.md lines 291-297). `Flyout.xaml:50-62` (`FlyoutButton`): the IsMouseOver trigger has no IsEnabled condition, and WPF keeps IsMouseOver true over a disabled button, so a disabled button still lights; `IsKeyboardFocused` (56) is true after a mouse click on a `Button`, so the amber border stays.
- **Why:** rule: design.md section 6, pressed (`MenuHeaderButtonSunken`, line 287) and 0.45 disabled; "Keyboard focus" (line 288). The "no hover when disabled" rule (line 289) is written for rail and menu-bar icons; for other buttons it is "dimmed".
- **Fix:** add a pressed trigger (and disabled) to the cross in `Flyout.xaml`; a `MultiTrigger` with `IsEnabled=True` for the button hover. Focus only from the keyboard needs code, not a trigger. Attaching `IconFrame` to the cross is more than needed.
**Effort:** small. **Recommendation:** Yes (pressed state is the fair gap; focus part optional).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3472. IconFrame: the focus line beats open and pressed, and a click leaves it on (01.9)
- **What:** `IconFrame.cs:126-129`: the focus line is chosen last and beats open and pressed. Only a host that takes focus on a mouse click (a `Button`, `StripButton`, `EdgePanelStyles.xaml:15-34`) keeps it after a click; the Border hosts (battery, volume) do not. Enter/Space in `MakeFocusable` has no pressed flash, but design.md says only "does what a click does" (line 313).
- **Why:** rail icons keep an accent border after a click, while the frame is meant for keyboard focus (design.md section 6, line 288).
- **Fix:** show the focus line only for keyboard focus (and let open win over focus), for Button hosts.
**Effort:** medium. **Recommendation:** Later (cosmetic; the focus-only-from-keyboard code is the larger part).
**Answer (the owner, 17 Dec 2026):** Later.

### 3473. Icon-only buttons in Settings have no screen-reader name (05.5)
- **What:** `SettingsMenuBarPanels.cs:73-74` `SmallButton("↑"/"↓", ...)`; the helper (`51-55`) sets only Content, MinWidth, Margin, Padding. No AutomationProperties in that file.
- **Why:** rule: design.md section 12 point 6 ("a screen-reader name on every new button").
- **Fix:** set `AutomationProperties.Name` to "Move {label} left/right" (and a tooltip) in the loop.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3474. Startup list: filter buttons show on/off by bold text only (06.12)
- **What:** `StartupWindow.xaml.cs:128-142, 179-182`: the "All / Programs / Services / Turned off" row is a single-choice filter of plain buttons, the chosen one differs only by `FontWeight`. The header comment (lines 1-4) still says Turn off and the admin button are not built, but both are (`232-260`). Confirmations use `MessageBox.Show` (`169`, ~`228`).
- **Why:** the active filter is hard to see on some themes; nothing for a screen reader; unthemed boxes pop over a themed window. Rule: design.md section 6 (on state), section 12.
- **Fix:** toggle or radio-style buttons with a visible on state and the selected state for screen readers; `RodaMessage` for the confirmations; correct the header.
**Effort:** medium. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3475. Pause/Resume is an on/off drawn as a button; filter chips show selection by border only (09.4)
- **What:** `ClipboardPopupWindow.xaml.cs:265-271` swaps the Pause/Resume label, border colour and name. `:281-285` the four chips show selection by font weight and border brush.
- **Why:** Pause (capture on or off) breaks flyout-template.md line 51 ("Something that is on or off is a switch, never a button"). The four chips choose one of four views, which is not on/off, so "must be switches" does not apply to them. They still lack a selected look through the shared on-state plate (design.md line 282).
- **Fix:** Pause: a `RodaSwitch` ("Capture") in the title strip (`FlyoutFrame.TitleEnd`). Chips: the shared on-state look (radio-style), not a switch.
**Effort:** small. **Recommendation:** Yes (confirmed rule break for Pause; chips are polish).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3476. The clock's pin is a hand-made Border button (09.5)
- **What:** `Clock.Box.cs:49-54` `_pin` is a plain `Border` with `Cursor.Hand` and `MouseLeftButtonUp`. Opacity 1/0.4 shows on/off (135) and the tooltip is set on each `UpdateBox` call (138). It is not focusable and has no automation name. The clock shows only in safe mode on the desktop build and always in RodaPE (`MenuBarExtensionsShellExtension.cs:41-47, 65`).
- **Why:** No hover, pressed or focus state, no keyboard, no screen-reader name, and the on/off is shown by opacity. Breaks design.md section 6 and section 12 points 5 and 6. Exposure is limited to safe mode and RodaPE.
- **Fix:** A `ToggleButton` in the strip/`IconFrame` look (`IconFrame.SetSelected` for pinned), with `AutomationProperties.Name`.
**Effort:** small. **Recommendation:** Yes (small, confirmed; limited exposure).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3477. Items with no screen-reader name: Battery, Search, tray icons (09.8, 10.5)
- **What:** `BatteryItem.cs:33-36` `_frame` is a focusable `Border` (`MakeFocusable`); the tooltip sits on the UserControl and no `AutomationProperties` are set. `AccessibleNames.cs:22-30` only names `ButtonBase` and `MenuItem` (from their tooltip). Still unnamed: `Search.xaml:7-20` (a MenuItem with a `Path` header, no tooltip, starts collapsed) and `SystemTrayIcon.xaml:19-26` `IconHit`, a `Border`. `IconFrame.MakeFocusable` (`IconFrame.cs:89`) sets no name. Volume does set one (`VolumePanelItem.cs:35, 42`).
- **Why:** Narrator reaches the battery, the search item and each program's tray icon with Tab and reads nothing useful. design.md section 12 point 6. Checked by the verifier and dropped from this card: the free-spin CheckBox and the ScreenGrab item are already named through `AccessibleNames`. The Network item gets its name from its tooltip, set after first layout (`NetworkMenu.xaml.cs:176-197`) while `Apply` runs on SizeChanged, so whether it is named in time is UNSURE; a run with Narrator would settle it.
- **Fix:** Best once: have `IconFrame.MakeFocusable` set the name from the tooltip (see 01.5). Otherwise name `_frame` in `Refresh` with the tooltip text, give Search a static name, and bind `IconHit` to its tooltip text.
**Effort:** small. **Recommendation:** Yes (fix once in `MakeFocusable`).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3478. Keyboard layout list rows are not FlyoutRows (09.9)
- **What:** `KeyboardLayoutMenu.xaml:61-88` has `Focusable=False` on list and items (61, 66). Hover and selected share `RodaBarRise` (77-82), there is no pressed state, and padding is 14,6 with two or three text lines, not a 36 row. The search box (44-45) is a `DecoBorder`, so its corner is cut as the design wants.
- **Why:** Breaks the flyout-template.md row rule (36 high, raised under pointer, pushed in while pressed). Pointer and keyboard selection cannot be told apart, and a screen reader cannot move through rows.
- **Fix:** Use the `FlyoutRow` look for the item template and give selection its own colour. Making the list focusable is part of 3153A.
**Effort:** medium. **Recommendation:** Later (keyboard half waits for 3153A; do the row look with it).
**Answer (the owner, 17 Dec 2026):** Later.

### 3479. Volume and Network flyout rows are hand-made buttons (10.3, 10.7)
- **What:** `VolumeFlyout.cs:208-216` `Clickable` has `Focusable = false` and its own hover `Color.FromArgb(0x30,128,128,128)`; used at 230, 267, 287, 315, 329, 337, 376. In the Network flyout `RowButton` (`NetworkMenu.xaml:16-32`) has only an `IsMouseOver` trigger and is not `FlyoutButton` (used at 258). The list `lstNetworks` and its items are `Focusable="False"` (172, 177) and join on `PreviewMouseLeftButtonUp` (`NetworkItem_Click`, `NetworkMenu.xaml.cs:439-449`).
- **Why:** Breaks flyout-template.md ("No literal colour in a flyout", line 37; the shared Row, line 46). Corrected by the verifier: keyboard navigation of flyouts is already 3153A (flyout-template.md:70, "Still to do: 3153A"), so it is not a new finding. "Other network" and "Forget" are plain Buttons without `Focusable=False`, so they are not shown to be unreachable. The `SectionHeader` font size 11 matches the template (line 40) and is not a defect. The Volume Programs fold stays as built (flyout-template.md:24-26); only the row chrome is in scope.
- **Fix:** Take the Volume row hover from `RodaBarRise` and add Enter/Space. Put the hidden-network row on the shared flyout button style and join on Enter/Space. Leave arrow-key navigation to 3153A.
**Effort:** medium. **Recommendation:** Yes (row chrome only; keyboard navigation stays with 3153A).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3480. Menu-bar speaker (Volume.xaml) is not wired to FlatMenuButton / IconFrame (10.4)
- **What:** `Volume.xaml.cs:21-28` never calls `FlatMenuButton.Apply` or `Box`. `VolumeFlyout.cs:164-165` `IconFrame.SetOpen(target, ...)` gets the `Volume` UserControl (`_hit`, :116). `IconFrame.Attach` is only called from `FlatMenuButton.Apply` (`FlatMenuButton.cs:34`), `VolumePanelItem.cs:37`, `BatteryItem.cs:35` and `SystemTrayIcon.xaml.cs:42`.
- **Why:** The speaker has no `IconFrame` open state while its popup is open. design.md section 6. The item uses `RodaMenuItemButtonMenuStyle`, so it still has the theme's own hover; "no frame at all" is not shown.
- **Fix:** Call `FlatMenuButton.Apply(miOpenVolume)` in the Volume constructor and make the flyout's `SetOpen` target the MenuItem (the Volume constructor has it).
**Effort:** small. **Recommendation:** Yes (small, confirmed open-state gap).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3481. RodaSwitch and SpeedSlider: no focus or hover look, literal knob colour (10.6)
- **What:** `RodaControls.xaml:6, 33` set `Focusable` False and `:21` `Fill="White"`; there is no hover or focus trigger.
- **Why:** Breaks flyout-template.md:37 (no literal colour in a flyout) and the focus state in design.md section 6. Corrected by the verifier: the 0.5 disabled opacity at `RodaControls.xaml:24` is allowed (design.md:289; the 45% rule is for rail and menu-bar icons), so do not change it. Keyboard use of flyouts is 3153A.
- **Fix:** Use a theme brush for the knob; add hover and focus triggers from the `RodaIcon*` keys.
**Effort:** small. **Recommendation:** Yes (the literal colour is a clear break).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3482. Rail chevron buttons: own style, no press state, not focusable (10.8)
- **What:** `SystemTray.xaml:39-59` `RailChevron` has `Focusable` False, hover `RodaBarHover`, disabled opacity 0.3 and no press. `RailIconSpace.cs:83` `StrokeThickness = 3`. The buttons do have `AutomationProperties.SetName` (`RailIconSpace.cs:95`), and the wheel also scrolls (70-73).
- **Why:** A keyboard user cannot scroll the program icons that are out of view. Whether a scroll chevron is a "rail or menu-bar icon" for the IconFrame and 45% rule (design.md:289) is the reviewer's reading, not a stated rule.
- **Fix:** Make the chevrons focusable and add a pressed state. Treat IconFrame and 45% as a design question for you.
**Effort:** small. **Recommendation:** Yes (focus and press); the frame is your call.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3483. The program panel's pin has no "switched on" plate (11.2)
- **What:** `AppBarPanel.xaml.cs:154-162` never calls `IconFrame.SetSelected`; the status panel's pin does (`PanelWindow.xaml.cs:276`). `PinButton` uses `StripButton` (`AppBarPanel.xaml:64`), which carries `IconFrame.FrameName` (`EdgePanelStyles.xaml:24`), so `SetSelected` would work. Line 156 has a literal `?? Brushes.Orange` fallback.
- **Why:** design.md section 6 / :282 lists "the pin pinned" under Switched on. The same pin looks different on the two panels, and a theme that sets `RodaIconOn` is ignored. A look, not a failure.
- **Fix:** Call `IconFrame.SetSelected(PinButton, _options.Pinned)` in `UpdatePinLook`; drop the `Brushes.Orange` fallback.
**Effort:** small. **Recommendation:** Yes (small, confirmed).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3484. Status panel text buttons and fold rows lack disabled, pressed and focus looks (11.3, 12.7)
- **What:** `AppBarPanel.xaml:25-49` `LineButton` has only IsMouseOver and IsKeyboardFocused triggers; callers set `IsEnabled = false` and `Opacity = 0.45` by hand (`AppBarPanel.Android.cs:315-316`; `Phone.cs:307, 491`). In `PanelWindow.xaml` the templates at 51-78, 80-107, 154-180 have hover and focus but no pressed or disabled state, and `FoldRow` (246-261) is a bare Border with `FocusVisualStyle` null: no hover and no visible keyboard focus. `Chip` does have a disabled state (135).
- **Why:** A disabled WPF button still reports `IsMouseOver`, so "Clear cache" and the phone buttons light on hover while disabled (WPF behaviour, from the verifier's knowledge, not run). Corrected by the verifier: design.md:287-289 limits "pressed" to the bars, Settings buttons and dialogs, and "no hover, press or focus" to rail and menu-bar icons; panel rows are in neither. So the "move everything to IconFrame" part is not required by the rule text, and section 12 point 6 is about names, not states.
- **Fix:** Add an `IsEnabled=False` trigger to `LineButton` (no hover; opacity 0.45 in the style so callers stop setting it). Give `FoldRow` a hover and a focus frame. A pressed look is optional.
**Effort:** small. **Recommendation:** Yes (disabled hover and FoldRow focus are real; the rest is optional).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3485. Clock window choices and alarm switch: no selected state or focus look (11.9, 12.9)
- **What:** `ClockWindow.cs:159-175` marks the chosen button only by `Tag = "sel"` (171), with no UIA selection state. `SlideSwitch` (`PanelWindow.xaml:293-339`) has no focus look; the alarm instance is `Focusable = false` (`PanelWindow.Timers.cs:398`) but has an automation name (400).
- **Why:** Narrator says "Off, button / Block, button / Both, button" with no sign of which is chosen, and the alarm switch is mouse-only. Corrected by the verifier: the "unstyled Act buttons" point is wrong (`RodaDialogWindow`, `ClockWindow.cs:53`, gives them the shared Button style, `Themes/Default.xaml:755`). `RodaSwitch` is in `Roda.MenuBarExtensions` and `Roda.ActionCentre` does not reference it; flyout-template.md:48 is about rail and menu-bar flyouts, not the status panel's clock card.
- **Fix:** Selection state through `AutomationProperties` (or radio buttons styled as toggles). Make the alarm switch focusable and give `SlideSwitch` a focus look (smaller than moving `RodaSwitch`).
**Effort:** small. **Recommendation:** Yes (small; screen-reader and keyboard gap).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3486. Feature bar buttons: no keyboard focus, no open or pressed state, own flat style (13.3)
- **What:** `Focusable = false` on menu, layout, back/reload, program tabs and close (`FeatureBar.cs:141, 168, 175, 371, 403`); fixed `Lit`/`Hover` literals (`:197-198`); the layout button has no open state (`OpenLayoutMenu` `:247-252` sets none). There are three flat templates, not four: `FeatureBar.FlatTemplate` (`:209`), `GameLibraryWindow.FlatButton` (`:415`, reused by `ConsoleLibraryView.cs:476`) and `FeatureWallpaper.FlatButton` (`:95`). Library disabled opacity is 0.4 (`GameLibraryWindow.cs:427`; `design.md:289` says 0.45-0.5). Screen-reader names do exist (`AccessibleNames` turns a tooltip into the name).
- **Why:** keyboard users cannot reach the bar, and the buttons lack the states in design.md section 6 (open, pressed, focus, disabled). Whether `Focusable = false` is deliberate (the bar must not take focus from the program in front) is not stated in the code; it may be a choice.
- **Fix:** one shared flat style that reads the `RodaIcon*` keys, with focus and states; delete the other two. Decide first whether the bar may take keyboard focus.
**Effort:** large. **Recommendation:** Later (large; settle the focus question first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3487. Literal colours in ordinary UI: room dialogs, Settings page and the info stamp (13.14, 16.9)
- **What:** literal colours in `WebPageDialog.cs:20, 162` (`Firebrick`), `WebPageWindow.cs:81, 88, 99-100` plus a default `Button` "Try now" (`:103`), `StripWindow.cs:26-28`, `ConsoleLibraryView.cs:48-55`, `GameLibraryWindow.cs:36-42`; the info stamp keeps two hard-coded palettes and picks one by guessing `IsLightBackground()` (`InfoStampView.cs:63-65, 138-141, 193-195, 206-207`), with sizes 13, 18, 10.5 (`:33, :40, :85`). Rule: design.md section 5, colours come from theme keys (design.md:250). The poster, library and wallpaper surfaces are deliberately dark, and the web page window sets its own dark background on purpose (`WebPageWindow.cs:81-83`). Other cited files (AnswerWindow, FeatureDesktopsPage, FeatureWallpaper, `Ai.cs:323-341`) were not re-read.
- **Why:** the page dialog and the Settings page drawing ignore the theme; a theme with its own colours cannot change the stamp.
- **Fix:** theme keys for the dialog, the Settings page and the stamp (`RodaStampWarn/Bad/Bar/Heat/Rule/Track` style keys); leave the posters. Ask whether the library should follow the theme.
**Effort:** large. **Recommendation:** Later (start with `WebPageDialog`, the clearest case).
**Answer (the owner, 17 Dec 2026):** Later.

### 3488. Tiles are not named for a screen reader: library tiles and the menu-bar search button (13.4, 17.4)
- **What:** library tiles are a `Border` with `MouseLeftButtonDown` and the name only as `ToolTip` (`GameLibraryWindow.cs:451-470`, `ConsoleLibraryView.cs:393-398`). `AccessibleNames` registers only `ButtonBase` and `MenuItem` (`AccessibleNames.cs:28-29`), so a `Border` gets no name. The libraries do have a keyboard path (`ConsoleLibraryView.cs:430-456` `OnKey`; `GameLibraryWindow` has `Focusable = true` at `:141`). In menu-bar mode the search header (`FileSearchBox.xaml:77-87`) is a bare `Path` with no `ToolTip` or `AutomationProperties.Name`; the rail mode sets a ToolTip (`FileSearchBox.xaml.cs:42`). `BarObjectUi.AttachMoving` (from `FileSearchMenuBarExtension.cs:54`) sets none. Rule: design.md section 9 and section 12 point 6.
- **Why:** Narrator reads nothing useful for the tiles and for the search icon on the bar.
- **Fix:** give the tiles an `AccessibleBorder`-style name; set the ToolTip (or Name) on the search header in both modes. The strip window needs nothing beyond a note: its action is reachable through the bar tab.
**Effort:** medium. **Recommendation:** Yes (names are cheap and the checklist asks for them).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3489. Window bar close button has no pressed or disabled state and a literal white stroke; progress colours are literal (15.6, parts c and d)
- **What:** `src/Roda.Taskbar/RodaBar.xaml`: `RodaBarCloseButton` (`:105-131`) has only `IsMouseOver` and `IsKeyboardFocused` triggers, and `:121` sets `Stroke` to the literal "White". Progress colours `#FF3FA85A`, `#FFE0A820`, `#FFD04B4B` are literals at `:198, :221, :225`. Rules: design.md section 6 (states) and section 5 (theme keys). Raised-at-rest amber on the window bar is allowed (2900A).
- **Why:** the close button does not show pressed or disabled, and a theme cannot recolour the stroke or the progress strip.
- **Fix:** theme keys for `:121` and the three progress colours; add pressed and disabled triggers to the close button.
**Effort:** small. **Recommendation:** Yes (small, mechanical).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.


## 5. Other bugs

### 3490. Log level after an unclean end is not Debug as Roda says (02.1)
- **What:** `Program.cs:281-282` puts Debug in the options when the last run did not end cleanly and logs that. `ManagedShellLoggerProvider.cs:28-30` then runs `SetupLoggingSeverity()`, and `66-69` sets `ShellLogger.Severity` and `_settings.LogLevel` from `rodaSettings.LogSeverity` only. `afterUncleanEnd` is used only at `Program.cs:157, 281, 292`; nothing else sets the severity. Not run.
- **Why:** after a crash the log claims detailed logging but runs at the user's normal level. The crash-diagnosis feature does nothing, and the log line is untrue.
- **Fix:** let the options value win at start (read `_settings.LogLevel` in the constructor and follow `rodaSettings.LogSeverity` only on `PropertyChanged`), or set the severity from Program.cs. Add a test of the start level (see the test card for 02.6).
**Effort:** small. **Recommendation:** Yes (the crash log is the point of the marker).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3491. SoMe window redraws everything and jumps to the end on every model change (06.5)
- **What:** `SomeWindow.xaml.cs:61` `_model.Changed += Redraw`; `DrawMessages` (`186-204`) clears and rebuilds up to 200 lines and ends with `_scroll.ScrollToEnd()`. `SomeRoomModel.cs:109,116,143,159,201`: `Handle` ends with `Changed?.Invoke()` for every engine message, so a message in another conversation triggers it.
- **Why:** while reading older messages the view is thrown to the bottom whenever anything arrives anywhere; about 400 `TextBlock`s are rebuilt per event.
- **Fix:** scroll to the end only when the view was already at the bottom (or the conversation changed, or the user sent), and redraw the message list only when the selected conversation's lines changed.
**Effort:** medium. **Recommendation:** Yes (annoying in normal use).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3492. Welcome: a language picked with the arrow keys is never saved (06.6)
- **What:** `Welcome.xaml:84` hooks only `DropDownClosed`; `Welcome.xaml.cs:204-214` saves there; `btnStart_Click` (`231-240`) compares with `_initialLanguage`. Arrow keys on a closed `ComboBox` change the selection without a drop-down (WPF behaviour, not run). `cboTheme` already uses `SelectionChanged` with `_loading` (`218-220`).
- **Why:** a keyboard user picks "Norsk" with Down, presses "Start using Roda", and nothing changes and nothing restarts.
- **Fix:** handle `SelectionChanged` guarded by `_loading`, as `cboTheme` does.
**Effort:** small. **Recommendation:** Yes (first-run page; small).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3493. Change board: fields have no screen-reader names, and the window is too tall for small screens (04.9)
- **What:** no `AutomationProperties.Name` on the board's boxes (`BoardWindow.xaml.cs:28-42`, `Row` at `154-158`). The board's buttons (`Btn`, `78-83`) have words as content, so they are named; design.md section 12 point 6 says "a screen-reader name on every new button", not every control, so the text boxes are good practice, not a rule break. The window is 1180 x 700 with `ResizeMode=NoResize` (`BoardWindow.xaml:8-13`): at 1366 x 768 and 125 percent (1093 x 614 DIP) it is taller than the screen (700 > 614), which the reviewer did not say.
- **Why:** on a small laptop the bottom of the board cannot be reached.
- **Fix:** set names in `Row` and on the three top-bar boxes; bind `MaxWidth/MaxHeight` to the work area or allow resizing as Roda Settings does.
**Effort:** small. **Recommendation:** Yes (the size problem is real).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3494. Enter in the clipboard pop-up pastes the selected row even when a button has focus (09.3)
- **What:** `ClipboardPopupWindow.xaml.cs:301-340` window `PreviewKeyDown`: Enter pastes the selected row and sets `Handled` whatever has focus. Delete (342) and Ctrl+Z (352) are only limited by `!txtSearch.IsFocused`. No `Focusable=False` on the buttons in `ClipboardPopupWindow.xaml`.
- **Why:** A keyboard user tabs to "Clear all" or "Delete" and presses Enter: the selected entry is pasted into the other program instead. Buttons can never be pressed with Enter.
- **Fix:** Handle Enter only when the focus is the search box or the list (skip when focus is a `ButtonBase`). Apply the same guard to Delete and Ctrl+Z.
**Effort:** small. **Recommendation:** Yes (wrong action on a destructive-looking key).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3495. Phone pairing screen is overwritten by a check already running (08.1)
- **What:** `PhoneRoomService.cs:155` returns early only at the start of `CheckAsync`. `StartPairing` sets `_stage = Pairing` at 403 under the lock; `Set` (357-369) writes `_stage = stage` unconditionally (364), and the check ends in `Set` at 190-209 after awaiting adb calls.
- **Why:** The user presses "Add your phone" while the timer-driven check is in flight. The QR code appears, the stage flips back to NoPhone or Away, the QR code vanishes, and the 3-minute `PairAsync` goes on invisibly.
- **Fix:** In `Set`, take the lock and skip the write while `_stage == Pairing`.
**Effort:** small. **Recommendation:** Yes (breaks the pairing flow).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3496. Time-sync setting is read once; unticking it changes nothing until restart (11.1)
- **What:** `ActionCentreHost.Clock.cs:36` `if (_options.TimeSyncCheck)` is the only reader (also `ActionCentreSettingsAdapter.cs:91`, live). The adapter's `PropertyChanged` handler (21-29) forwards only Placements, TasksFile and ClockCounts. `SettingsClockPanel.cs:499` only writes the setting. The timer and `SystemEvents.TimeChanged` hook are set up once (38-48).
- **Why:** The user unticks the check; the 2-minute and 6-hour timer keeps running and "The clock is wrong" alerts keep coming until restart. Ticking it on does nothing until restart. Breaks "A change applies at once" (design.md:102; section 12 point 10).
- **Fix:** Create the timer always and read `_options.TimeSyncCheck` on each tick (and in `RecheckTimeSyncSoon`), returning when off.
**Effort:** small. **Recommendation:** Yes (setting that does nothing).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3497. Folder paths ending in a backslash break quoted command lines (10.14, 12.5)
- **What:** `VigilRunnerBridge.cs:171` builds `--target \"{driveRoot}\"` from `DriveInfo.Name` (`C:\`, `AlertSources.cs:118-121`), so the line ends `"C:\"` and the backslash escapes the quote. `FreeSpaceRules.cs:119-120` avoids exactly this. `preview.json` has no reader in src (single hit, `VigilRunnerBridge.cs:170`). The default `OpenFreeSpace` (`AlertSources.cs:184-188`) is replaced at `Program.cs:299`; the verifier did not check whether that line is inside `#if !RODAPE`. `ScreenGrabMenu.xaml.cs:84` does `"\"" + folder + "\""` with a guard `Directory.Exists(folder)` (78); `LastFolder` (`ScreenGrabService.cs:147`) is whatever the grabber reported. RodaPE only.
- **Why:** In RodaPE, "Clean up space" starts the PEroxide preview with a mangled argument list and fails with nothing shown (a hidden run; the bare `catch { }` hides start errors). "Open the folder" gives Dossier `E:"` for a drive root, and `Directory.Exists("E:\")` is true so the guard passes; whether `LastFolder` can be a bare drive root was not seen.
- **Fix:** Use `FreeSpaceRules.PeroxideArgs` (or its `DriveArg`) for the preview (deduplicates). Trim or double the trailing backslash for the screen-grab folder. Decide what the user sees after the preview or hide the button in RodaPE.
**Effort:** small. **Recommendation:** Yes (confirmed broken command line).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 5a, branch claude/review-b5a-core: command line fixed with FreeSpaceRules.PeroxideArgs and a trailing-backslash quote helper. Not built: what the user sees after the preview, or hiding the button in RodaPE (a design choice). Left: decision 3812 (what RodaPE shows after the preview). Built as 3812A (PR 415): RodaPE shows a status alert after the preview starts; not run in RodaPE.

### 3498. Chocolatey helper cannot work for a standard user (result file folder check) (15.1)
- **What:** `ProgramsService.cs:256` puts the result file in Roda's `Path.GetTempPath()`; the helper (`Roda.Programs.Elevated/Program.cs:42-45`) rejects any parent that is not its own temp. When the prompt runs the helper as another account (`ProgramsService.cs:205-215`), the temps differ, `Main` returns 2 (`Program.cs:84-86`) and Roda shows "ended without a result" (`:291`). The control file sits beside the result file, so it has the same problem. Not run; read from both sides.
- **Why:** for a standard user, Chocolatey installs and updates through the helper fail every time.
- **Fix:** pass a result folder both accounts can reach (a per-run folder with an ACL for the helper's account), or let the helper accept a folder the calling user owns after checking the ACL.
**Effort:** medium. **Recommendation:** Yes (the feature does not work for standard users).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Not built in batch 5a: the result folder must be reachable by both accounts, and a user-writable folder that an admin process writes into opens link and pre-planting attacks; the UAC-as-other-account flow cannot be run here. Needs a design with the owner. Decision 3806 asked of the owner (A: shared result folder; B: say a standard user needs an administrator account). Built as 3806B (PR 415): a standard user is told before the prompt that Chocolatey programs need an administrator account.

### 3499. Turning Roda's desktop off beside Explorer leaves Explorer's icons hidden (16.1)
- **What:** `DesktopManager.cs:24` `IsEnabled => _settings.EnableDesktop && ...`; `:254-258` `ToggleDesktopIcons` acts only `if (IsEnabled)`; `:537-557` on "EnableDesktop" off (non-shell) calls `TeardownDesktop()` -> `:251` `ToggleDesktopIcons(true)` with the setting already false. The hide is at `:148`. What `ShellHelper.ToggleDesktopIcons` does is ManagedShell code (not in the worktree; assumed from its name).
- **Why:** after you switch Roda's desktop off at run time, Explorer's own icons stay hidden until Explorer restarts.
- **Fix:** call `ShellHelper.ToggleDesktopIcons(true)` in `TeardownDesktop` without the `IsEnabled` guard.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3500. roda_quit tool throws when Roda does not end in time (18.3)
- **What:** `dev/Roda.Mcp/RodaTools.cs:188` `q.WaitForExit(25000);` ignores the result, `:189` reads `q.ExitCode`; `:193` says "20 seconds" while the wait is 25 s. Called from `Rebuild` `:125`, `Start` `:103`, `Build` `:93`, `Quit` `:120`.
- **Why:** if `Roda.exe /quit` is still running after 25 s, `ExitCode` throws and the tool returns an error instead of the advice "Do not kill it".
- **Fix:** `if (!q.WaitForExit(25000)) return "... did not end within 25 s ...";` before reading `ExitCode`.
**Effort:** small. **Recommendation:** Yes (killing Roda leaves the taskbar on auto-hide, so the advice matters).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3501. Dossier gets a broken folder argument for a path ending in a backslash (01.3, 04.16)
- **What:** `FileManagerChoice.cs:40` builds `--explorer "{target}"` with no escaping, and `OpenLocationInWindowCommand.cs:64` quotes the same way for Explorer (`$@"""{args}"""`). A trailing `\` before the closing quote is a literal quote under the standard argument rules, so `D:\` goes wrong. How Dossier parses its command line is not in the repo, and whether any caller passes such a path was not traced; the default file manager path was traced only to the Dossier branch (`:56-60`).
- **Why:** "Open in window" on a drive root may open the wrong place or fail.
- **Fix:** double a trailing run of backslashes (or trim it unless the path is a drive root) in both places; add a `D:\` test.
**Effort:** small. **Recommendation:** Yes (cheap; drive roots are a normal target).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3502. Garrio client reconnects with no pause after a connection that closes at once (01.2)
- **What:** `GarrioClient.cs:196-197`: after `Serve` returns, `continue` with no delay; the delay at line 200 is reached only when no pipe was found. The trigger is contrived: an engine that keeps accepting and closing.
- **Why:** the loop connects, drops and goes round as fast as it can, firing `StateChanged` (a post to the UI thread) each pass and burning CPU.
- **Fix:** wait about 1 s when the connection lasted under a second.
**Effort:** small. **Recommendation:** Later (contrived trigger).
**Answer (the owner, 17 Dec 2026):** Later.

### 3503. IconFrame overwrites the host's Opacity (01.10)
- **What:** `IconFrame.cs:107-108`: disabled sets `host.Opacity = 0.45`; re-enabled sets `host.Opacity = 1`, not the earlier value. The verifier found no host with its own Opacity (not searched exhaustively), so no victim is shown yet.
- **Why:** an icon dimmed by a style would lose that after one disable and enable.
- **Fix:** `ClearValue` or restore the old value.
**Effort:** small. **Recommendation:** Yes (one line, no victim today).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3504. FolderView: dead null check and a loose desktop-path match (01.15)
- **What:** `FolderView.cs:21` reads `location.IsDesktop` before the null check at 29, so the null branch is dead. `ShownOnDesktop` (`63-64`) uses a culture `StartsWith` with no separator and `==`. The three callers pass non-null items (`StacksScroller.xaml.cs:82-84`; `DesktopIcons.xaml.cs:56,62` not traced) and the items come from enumerating the desktop folder, so a `DesktopOld` sibling would not show up.
- **Why:** a nit, no known failure.
- **Fix:** drop the dead null branch; use an ordinal-ignore-case compare.
**Effort:** small. **Recommendation:** Yes (cheap tidy).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3505. DesktopIcon drag can never start again after one (0,0) mouse position (01.16)
- **What:** `Icon.xaml.cs:353-363`: `inDrag = true` (355), then an early `return` at 363 on (0,0); the only reset is at line 400. After one such move the `!inDrag` guard blocks every later drag. How often (0,0) arrives is unknown.
- **Why:** the icon ignores dragging until rebuilt.
- **Fix:** move `inDrag = true` below the check.
**Effort:** small. **Recommendation:** Yes (one-line move).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3506. Child processes keep running after cancel or timeout (01.17, 03.14)
- **What:** `ProcessRunner.cs:123` rethrows caller cancellation without `Kill` (the kill at 125 is only the timeout branch); `Run` (`61-73`) blocks on `GetResult()` after `WaitForExit(timeoutMs)`, so a hung grandchild holding the pipes defeats the timeout (not run). The two `ProcessStartInfo` blocks (`35-53`, `84-102`) are copies and the `process == null` checks (56, 105) cannot happen with `UseShellExecute=false`. Also `PartState.cs:267-270` throws on timeout without `Kill`, and `280-282` sleeps in a loop of 120 x 500 ms; `RunUninstall` is called synchronously from `SpokeManager.cs:362` inside `Remove` (calling thread not traced).
- **Why:** cancelled or timed-out installers and helpers keep running; a hung grandchild blocks the caller.
- **Fix:** kill the process tree (`process.Kill(true)`) in the cancel and timeout branches; in `Run` wait for the read tasks with the remaining time; share one `ProcessStartInfo` builder.
**Effort:** small. **Recommendation:** Yes (leaked processes are visible to the user).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 5a, branch claude/review-b5a-core: the process tree is killed on cancel and timeout, Run waits for the read tasks inside the timeout, one StartInfo builder. Not built: the 120 x 500 ms sleep loop and the calling thread of Remove (not traced). Leftovers PR #405: removing a part runs on a worker thread. The 500 ms wait loop stays (it waits for Inno).

### 3507. GarrioOptions.Load throws on a damaged dev file; no length limit on the history key (01.18)
- **What:** `GarrioOptions.Load` (`GarrioOptions.cs:36-40`, parse at 44) has no catch around `ReadAllText` or `Parse`. `WindowsCredentials.Write` throws `ArgumentException` above 2560 bytes = 1280 chars (`WindowsCredentials.cs:16,72-73`); `HistoryKeyRules.Problem` (`46-52`) has no upper limit; `SetHistoryKey` (`GarrioSecrets.cs:37-39`) calls Write. The reviewer's line cites were wrong (files are shorter); callers up to the click handler were not traced.
- **Why:** a bad dev file or a very long pasted key throws from a UI path.
- **Fix:** add a 1280 limit in `Problem`; catch the parse error in `Load` and fall back (log it).
**Effort:** small. **Recommendation:** Yes (boundary input, small).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3508. SomeRoomModel: pending queues are filled before the send is known to work (01.19)
- **What:** `SomeRoomModel.cs:122-123, 131-132, 156-158` fill the queues before `_send` and keep them on false; `ConversationSeen` (`229-245`) returns at 232 for a known conversation without taking the pending open. Whether the engine emits "conversation" for an already-known contact on `open_dm` is not in the repo.
- **Why:** after a failed add the next `account_added` gets the wrong protocol and name; "open chat" on an existing contact does not select it and the entry steals the next new conversation.
- **Fix:** enqueue only when `_send` returns true. Confirm the engine event before changing `ConversationSeen`.
**Effort:** small. **Recommendation:** Yes (the enqueue part; check the engine event for the rest).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 5b, branch claude/review-b5b-ui: the queues are filled only when the send succeeds. Not built: ConversationSeen, because the engine event for an already-known contact is not in the repo. Left: decision 3811 (whether the engine sends the event for a known chat). Built as 3811A (PR 412): the engine always emits conversation for open_dm (Spoke-Garrio src/host.c), so ConversationSeen selects the known chat.

### 3509. FilesScan follows non-hidden links into other places (01.23)
- **What:** `FilesScan.cs:117-118` recurses when the entry is not a reparse point or not (hidden/system), so a plain junction or symlink is followed. The top-level subfolder is also enumerated directly (`88-92`, `Entries(sub, true)`), so a junction directly under the folder is walked even if the predicate is fixed.
- **Why:** the Files menu shows wrong sizes for a folder holding a link and may walk a huge tree or a loop.
- **Fix:** do not recurse into any reparse point; add the same check on `sub` at line 88.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3510. HotKey: re-registering a held key, and a one-thread message filter (01.24)
- **What:** `HotKey.cs:61-79` overwrites `_registered` on a second `Register()` (TODO at 63); `HotKeyManager.cs:16` hooks `ThreadFilterMessage` once. Callers (`ScreenGrabService.cs:224,234,252,276`) call `Register()` once per key; nothing shows a double registration or an off-thread register.
- **Why:** none shown.
- **Fix:** none now; note only.
**Effort:** small. **Recommendation:** No (no caller triggers it).
**Answer (the owner, 17 Dec 2026):** No.

### 3511. Flyout sizing: primary-screen limit and a double load of Flyout.xaml (01.11)
- **What:** `FlyoutFrame.cs:62-63` loads `Flyout.xaml` and sets `MaxHeight = PrimaryScreenHeight * 0.7`; `FlyoutTitleStrip.cs:25` loads it again; `AsMenuItem` (`64-74`) builds a strip, so a third parse. The doc `flyout-template.md` line 54 says "70 % of the screen's height", not "of the screen the flyout is on", so the multi-monitor claim is the reviewer's reading. Parse cost not measured.
- **Why:** two or three XAML parses per flyout open; a flyout may be too tall on a smaller second screen.
- **Fix:** merge `Flyout.xaml` once (a shared cached dictionary); the primary-screen limit is a fair note.
**Effort:** medium. **Recommendation:** Later (cost not measured, little effect).
**Answer (the owner, 17 Dec 2026):** Later.

### 3512. Update downloader: partial-file cleanup and checksum-file fallback match too loosely (03.11, 03.12)
- **What:** (03.11) `ReleaseFetch.cs:149` deletes `file.Name + "*.part"`, while `DownloadRules.cs:47-50` makes `PartName` as `name + "." + 12 hex + ".part"`; another file whose name starts with the same text loses its partial. Needs two such sibling assets in one folder; no `.sig` asset is downloaded today. (03.12) `Releases.cs:28-30` fallback accepts any `SHA256SUMS*` except `.asc`/`.sig`; `ReleaseRules.WhyNotSafe` (`152-160`) then refuses with "does not list the file". No release today has such a name (not checked on GitHub).
- **Why:** both are later-only failures.
- **Fix:** (03.11) filter with `Path.GetFileName(old).StartsWith(file.Name + ".")` and require the middle part to be 12 hex characters or empty. (03.12) fall back only to names matching `^SHA256SUMS(\.txt)?$`, or drop the fallback.
**Effort:** small. **Recommendation:** Yes (cheap and safe).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3513. StacksManager.serializeStacks has no error handling on a path the UI calls (03.4)
- **What:** `StacksManager.cs:310-313` and `369-373` have no try/catch; `AtomicFile.Write` throws on failure (`AtomicFile.cs:13-14, 45-49`). "Ends Roda" is overstated: `RodaApplication.xaml.cs:473-488` handles UI-thread exceptions with a panel message (`TellInPanel`, `e.Handled = true`) or a Yes/No error box; a restart only if the user says Yes.
- **Why:** on a write failure the collection has already changed, so memory and file differ afterwards, and the user gets an error box instead of a quiet log.
- **Fix:** catch and log (`ShellLogger.Warning`) as `SettingsFile` does; this is a disk boundary, so the catch is justified.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3514. Change board: "Add board..." can fail on an unwritable folder and keeps a dead path (04.6)
- **What:** `BoardWindow.xaml.cs:230` adds the path to `BoardFiles` before `234` `BoardStore.Save(path, fresh)`, unguarded (`BoardStore.cs:25-32` can throw IO/Unauthorized). The throw goes to the app's UI handler (`RodaApplication.xaml.cs:473-488`), not an instant crash.
- **Why:** a dead path stays in `BoardFiles`; `LoadBoard` (`210-215`) then shows "could not be read".
- **Fix:** create the file first inside the same try/catch as `Save()` (say the error through `Say`) and add the path to settings only after it worked.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3515. Change board: Import CSV catches only IO errors (04.7)
- **What:** `BoardWindow.xaml.cs:410` catches only IO/Unauthorized. `BoardCsv.cs:39-40` `ToDictionary` on the header row throws `ArgumentException` for two header cells that match ignoring case (for example "Title" twice). It throws before any card changes.
- **Why:** a CSV with duplicate headers throws an unhandled error to the UI handler.
- **Fix:** catch `ArgumentException` (or make the header read tolerant) and `Say` the problem.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3516. A control command that times out still runs later (04.8)
- **What:** `ControlChannel.cs:200-202`: `InvokeAsync` then `op.Wait(10 s)`; on timeout the operation stays queued.
- **Why:** the caller is told it failed, then the command runs when the UI thread frees up.
- **Fix:** keep the `DispatcherOperation` and call `op.Abort()` on timeout (false if it already started); say "not run" only if Abort succeeded.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3517. HibernateCommand's availability is read once and never refreshed (04.14)
- **What:** `HibernateCommand.cs:18-21` reads `CanHibernate()` once; registered as a singleton (`Program.cs:234`). Whether the menu refreshes elsewhere was not traced. The Sleep path turns hibernation on and hibernates at once (`SystemPower.cs:76-78`), so only an outside change (powercfg) matters.
- **Why:** the menu can show a stale Hibernate state after hibernation is switched on or off outside Roda.
- **Fix:** ask `CanHibernate()` when the menu opens (make `IsAvailable` a getter) and drop the unused event.
**Effort:** small. **Recommendation:** Later (needs an outside change).
**Answer (the owner, 17 Dec 2026):** Later.

### 3518. Unguarded boundary calls in OpenQuaero and the AI state pipe (04.15)
- **What:** `OpenQuaeroCommand.cs:25-28` `Process.Start` is unguarded after `File.Exists`. `AiStateChannel.cs:212-214` creates `pipe` outside any `using` and does not dispose it if `WaitForConnection` throws; `240-246` `ReadByte` on a client that sends nothing blocks a pool thread.
- **Why:** an error box from a failed start; a leaked pipe and a stuck pool thread.
- **Fix:** catch `Win32Exception` in Quaero and return false (the menu already greys the line when the exe is missing); in `Serve` use `using var pipe`.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 5a, branch claude/review-b5a-core: Quaero catches Win32Exception; the pipe is disposed if WaitForConnection throws (a plain using would be wrong, the pool thread owns the pipe). Not built: a silent client still blocks a pool thread in ReadByte; needs an async read design. Leftovers PR #405: the AI state pipe reads asynchronously with a 5 s limit.

### 3519. Windows API call types a wrong character for non-ASCII text (05.2)
- **What:** `SendToAi.cs:514-515` `KEYBDINPUT { ushort wVk; char wScan; ...}` with plain `[StructLayout(Sequential)]` (Ansi default). `TypeText` (`409-419`) feeds each char via `KeyInput(0, c, ...)` (`421-433`).
- **Why:** non-ASCII characters in a typed path go in wrong.
- **Fix:** `ushort wScan` and `(ushort)c` (smallest), or `CharSet = CharSet.Unicode` on the struct.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3520. The Programs menu fill can miss a program installed while a sort is running (05.3)
- **What:** `ProgramsMenuFillService.cs:46-52` drops the call while a fill runs. `AppGrabberService.cs:219-245`: `done.TrySetResult` runs before `InstalledAppsChanged.Invoke`, so a change seen during the handler goes to `ScheduleRead` (`309-326`), which starts a new read after 2 s while the first sort may still run; its handler then returns at line 46. AppGrabber raises once per completed read and nothing replays a dropped one.
- **Why:** a program installed at the wrong moment is missing from the Programs menu until the next change.
- **Fix:** set an `_again` flag instead of returning and re-run `OnListRead` in the `finally` when set.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3521. Language change in two Settings windows restarts Roda twice (05.10)
- **What:** `SettingsUI.xaml.cs:73` `_languageAtOpen` per instance and `814` restart per instance; `SettingsUIService.cs:117-130` makes cards as `SettingsUI` instances; `RodaApplication.xaml.cs:578-612` `RestartRoda` has no guard against a second call. Needs a card opened before the language change and still open when both close.
- **Why:** a double restart.
- **Fix:** compare against a static "language the running Roda drew with" (set once at start) and restart once.
**Effort:** small. **Recommendation:** Yes (cheap).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3522. PasteInto drops a second request silently while busy (05.17)
- **What:** `SendToAi.cs:298` `if (_busy) return;` (also `TypeInto`, `325`); `DeliverPictureCore` disposes the image in a `using` (`242-259`); `ShowNote` (`374`) is the existing way to tell the user.
- **Why:** the user pastes and nothing happens, with no sign why.
- **Fix:** `ScreenGrabber.ShowNote("Still sending the last one")` before returning (use a language-table text).
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3523. Update panel: "Update all" stays clickable during a single update, and the cancel token is never used (06.8)
- **What:** `SettingsUpdatesPanel.cs:196-206` disables `_btnCheck`, `_btnUpdate`, `_btnGoBack` only; `_updateCancel` (created at 202, used only at 207) is never cancelled or disposed. `SettingsSpokesPanel.cs:382` `_btnUpdateAll.IsEnabled = !_spokeBusy`.
- **Why:** a second click starts a second download of the same setup into the same folder, or `updateAllParts(includeRoda: true)` runs a different Roda setup while the first waits.
- **Fix:** disable `_btnUpdateAll` in `installRelease` and re-enable it with the others (or set `_spokeBusy`); add a Cancel or pass `CancellationToken.None` and delete `_updateCancel`.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3524. Startup list: after "No" on the admin question the old message shows (06.13)
- **What:** after "No", `Reload()` (`StartupWindow.xaml.cs:235, 249`) runs and `Fill` shows the stale `_message`. The other two claims are weak: `_log.Items.First(...)` at 174 can fail only if the log changed behind the window (not shown to happen), and `t.Result.List` null needs a hand-edited answer file. The repo rule is against defensive code for cases that cannot happen.
- **Why:** an old message stays on screen.
- **Fix:** clear `_message` on "No"; skip the `FirstOrDefault` and null guards.
**Effort:** small. **Recommendation:** Yes (the message part only).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3525. WatchdogRule counts a handed-over restart as a crash when the new copy starts slowly (03.16)
- **What:** `WatchdogRule.cs:44-47` counts a handed-over end with no other Roda. Mostly mitigated: `Watchdog.cs:193` calls `WaitForOtherRoda(TakeOverWait)` before `AfterEnd` (`213`), polling the mutex owner every 250 ms for up to 5 s (`39, 350-362`).
- **Why:** only a new copy that takes more than 5 s to get the mutex is counted as a crash.
- **Fix:** raise the wait or leave it.
**Effort:** small. **Recommendation:** No (mostly mitigated).
**Answer (the owner, 17 Dec 2026):** No.

### 3526. Removing a Spoke part: narrow catch lets an uninstall error escape (08.5)
- **What:** `SpokeManager.cs:352-380` deletes `place.Folder`; `PartState.cs:287-291` does `Directory.Delete(folder, true)`; `RemoveOldCopy` (328-339) the same. The `catch` at 371 is narrow. `PartFiles.RunUninstall` (`PartState.cs` ~280-285) starts `unins000.exe` with `UseShellExecute=false`, which can throw `Win32Exception` (for example an exe that needs elevation).
- **Why:** The exception escapes `Remove`. The recursive folder delete could only hit a folder Roda did not create if the record was written wrongly or edited (HKCU, same user, no gain); a part put by its own setup is refused (`OwnSetup`, 357).
- **Fix:** Widen the catch to `Win32Exception` and `InvalidOperationException` (the real bug). The folder guard (folder must be where `Places` puts the part) is optional hardening.
**Effort:** small. **Recommendation:** Yes (catch); the guard is optional.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3527. Desktop names containing "_" show a doubled underscore (07.5)
- **What:** `DesktopMenu.cs:112` `Text = DesktopButtonLogic.NameText(program, model.ShortName.Replace("_", "__"))`. The text goes into a plain `TextBlock` (110-118) inside a `DecoBorder` placed in a `StackPanel` used as the MenuItem `Header` (50-51). `NameText` (`DesktopButtonLogic.cs:73-74`) returns the string unchanged; the program name (`program.Trim()`) is not escaped.
- **Why:** WPF parses `_` as an access key only when a string header becomes `AccessText`, never for `TextBlock.Text`. A desktop `work_pc` reads `work__pc` on the bar. Not run.
- **Fix:** Drop the `.Replace`.
**Effort:** small. **Recommendation:** Yes (one-word fix).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3528. Failed background tasks leave windows stuck or stop a batch (07.7, 07.10)
- **What:** `AndroidRoomService.cs:401-405` runs `Task.Run(() => { foreach ... Install; Refresh(); })`; in `Install` (408-475) `engine.Install(apk)` (459) and the `L(...)`/`Ui` calls are not in a try. `MachinesRemoteDesktopWindow.cs:169-170` is `ContinueWith(..., OnlyOnRanToCompletion)` with no other continuation. Whether `WineDroid.Install` throws, and whether `RemoteDesktopSetup.Read` swallows its own errors, were not opened.
- **Why:** An exception ends the APK loop, skips `Refresh()` (the room does not show apps already installed in this batch), and is an unobserved task exception. A failed read leaves the inbound part of the Remote Desktop window disabled on "Reading Windows' settings..." and nothing is logged.
- **Fix:** try/catch around the body of the `foreach`, log, `RodaMessage.Show`, and `Refresh()` in a `finally`. For the Remote Desktop read, a second continuation for faults that sets `_inboundNote` to a plain failure line.
**Effort:** small. **Recommendation:** Yes (silent failures; both are small).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3529. .apk registration is skipped for any install path containing "\bin\" (07.8)
- **What:** `AndroidRoomService.cs:65` skips registration for any exe path containing `\.claude\` or `\bin\`. The comment at 57-58 says "a build in a work folder", so `\bin\` is meant for `bin\Debug` and `bin\Release`.
- **Why:** Roda in `C:\Tools\bin\Roda\Roda.exe` (or a portable copy under any `\bin\`) never registers `.apk`; double-click in Explorer does nothing.
- **Fix:** Match `\bin\Debug\` and `\bin\Release\` only (or use a build flag). Drop the `\.claude\` literal from product code.
**Effort:** small. **Recommendation:** Yes (developer-tree test written as a product rule).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3530. Edit window opens the wrong record when one is already open (07.9)
- **What:** `MachinesDialogs.cs:549, 1164, 1296`: `if (_open != null) { _open.Activate(); return; }`; `editing` and `protocol` are never read in that branch. (`NewMachineWindow.ShowFor` at 103 takes no arguments and is fine.)
- **Why:** "Edit..." on computer B while A's editor is open shows A; "Add an SSH computer..." while an RDP window is open shows the RDP window. The click seems to do nothing.
- **Fix:** If the open window is for a different record or protocol, close it (or reload it) before opening the new one.
**Effort:** small. **Recommendation:** Yes (small, confirmed).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3531. Files menu search box loses its caret while folders load (07.11)
- **What:** `FilesMenu.cs:96-112` `Opened` calls `Fill(waiting: false)` after each await (108). `Fill` (202-206) makes a new `TopLine` and a new `TextBox` with `Text = typed` (333-338), caret at 0; `FocusSearch` (452-457) only focuses. `Walk` guards with `!(_search?.Text.Length > 0)` (149); `Opened` does not.
- **Why:** While the three top folders are still being read, typing "inv" gives "vni" because the caret jumps to position 0.
- **Fix:** Skip `Fill` when text is typed (as `Walk` does), or keep one `TextBox` between fills.
**Effort:** small. **Recommendation:** Yes (visible typing bug, small fix).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3532. Category rename and "add to new category" accept blank and duplicate names (08.7)
- **What:** `ProgramsMenu.xaml.cs:1361-1362` `new Category(inputControl.Text)` and `1421-1423` `RenameMoves` then `category.Name = inputControl.Text`. `Input.Text` is the raw field (`Input.xaml.cs:8`); no blank or duplicate check.
- **Why:** A blank or existing name creates a nameless group or two groups with the same name. `Sections()`, `OfferSections` and `MainGroup` look categories up by name, so programs end up under the wrong box.
- **Fix:** Refuse (just return) when `string.IsNullOrWhiteSpace(text)` or another category has that name, ignoring case.
**Effort:** small. **Recommendation:** Yes (small, confirmed).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3533. Phone room holds its lock while calling other processes' windows (08.10)
- **What:** `PhoneRoomService.cs:503-516` `Show` holds `lock (_gate)` while calling `IsIconic`, `ShowWindow` and `SetForegroundWindow`; `Stage` (88) takes the same lock. A running process with `MainWindowHandle == 0` hits `else return; // still starting` forever.
- **Why:** A hung scrcpy can freeze the Phone room's UI; a scrcpy that runs but never opens a window can only be restarted by ending the process by hand. Rare.
- **Fix:** Read `running` and `h` under the lock and call the Win32 functions outside it. Treat a process that has run for about 15 s without a window as dead (kill and restart).
**Effort:** medium. **Recommendation:** Later (rare).
**Answer (the owner, 17 Dec 2026):** Later.

### 3534. Brightness item never re-checks once hidden (09.10)
- **What:** `BrightnessMenu.cs:32` starts Collapsed; `Loaded` reads once (50); `Show` (53-58) collapses when no screen answers. The flyout re-read is on `SubmenuOpened` (39-42), which cannot happen while hidden.
- **Why:** DDC/CI often does not answer at sign-in or while a monitor wakes. The button then stays hidden until the item is rebuilt (restart or moving it).
- **Fix:** Re-read on `SystemEvents.DisplaySettingsChanged` (an event, not a poll), or retry once after a few seconds.
**Effort:** small. **Recommendation:** Yes (button can stay hidden for the session).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3535. Converter window "Clipboard busy" never clears (09.15)
- **What:** `ClockConverterWindow.cs:270-283`: the success path resets "Copy" after 1.5 s (275-277); the failure path sets "Clipboard busy" (281) with no reset.
- **Why:** The button keeps saying "Clipboard busy" until the next successful copy.
- **Fix:** Share the reset timer for both paths.
**Effort:** small. **Recommendation:** Yes (small).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3536. SteppedControl keeps dragging after it loses mouse capture (10.9)
- **What:** `SteppedControl.cs:84-109`: `_dragging` is set at 88 and cleared only at 105 in `OnMouseLeftButtonUp`; `OnMouseMove` (95-99) tests `_dragging` only; no `OnLostMouseCapture`.
- **Why:** If capture is taken mid-drag (Alt+Tab, the popup closing), the button-up never arrives. Every later move over the control sets the volume until the next click. The popup is rebuilt on opening, which hides most cases.
- **Fix:** Override `OnLostMouseCapture` to clear `_dragging`, or return from `OnMouseMove` unless `e.LeftButton == MouseButtonState.Pressed`.
**Effort:** small. **Recommendation:** Yes (one override).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3537. MouseFlyout: one pending speed write for all devices (10.11)
- **What:** `MouseFlyout.xaml.cs:24` has one `_writeSpeed`, replaced at 131 on every device's slider, with one 350 ms timer (29-33).
- **Why:** With two mice listed, moving mouse A's slider and then, within 350 ms, B's writes B only. A's new value is shown but never sent.
- **Fix:** One pending action per device (a dictionary), or run A's pending write when B's slider moves.
**Effort:** small. **Recommendation:** Yes (small).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3538. Failures in the program panel are only written to the debug output (11.5)
- **What:** `Debug.WriteLine`-only catches at `AppBarPanel.xaml.cs:321, 332, 346, 402, 431`, `AppBarPanel.Android.cs:236, 273, 320` and `Phone.cs:57, 64`. What `_programs.Start` does for a missing file was not read.
- **Why:** Clicking a pinned program whose file was removed, or a drop of files that fails to pin, does nothing and says nothing. Corrected by the verifier: 332 is "also when the box is cancelled" and 346 is the same UAC-cancel case, where saying nothing is right.
- **Fix:** One helper that logs with `ShellLogger` everywhere; also tell the user for the start (321), the pin-drop (431) and the Android and Phone actions.
**Effort:** small. **Recommendation:** Yes (users told when a click fails).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3539. The program panel's Closed does not hide the docked phone screen (11.10)
- **What:** `AppBarPanel.Android.cs:33-40` `Closed` does not call `HideDock`/`Undock`. `AppBarHost.End` (`AppBarHost.cs:105`) calls `_panel?.Close()` directly, so `UpdateDock` (`Phone.cs:414`) does not run. After the handler sets `_phone = null`, the `_dockGrace` tick (`Phone.cs:429-433`) does `_phone?.Undock()` on null.
- **Why:** Switching the app bar off in Settings while the phone screen is docked may leave the scrcpy window on top of where the panel was. The code gap is confirmed; whether the window stays depends on the phone service, which the verifier did not read. A run with the screen docked and the app bar switched off would settle it.
- **Fix:** Call `HideDock()` and `_phone?.Undock()` before nulling `_phone`, and stop `_dockGrace`.
**Effort:** small. **Recommendation:** Yes (cheap and safe even if the consequence is mild).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3540. Windows Update alert is not posted again when a different update fails (11.13)
- **What:** `AlertRules.cs:112-128` tracks colour only; the class comment says that is intended (post on level change). Real for "windows-update" (`AlertSources.cs:152`). The same tracker serves the disk and CPU keys (`AlertSources.cs:122-123`).
- **Why:** The user dismisses "update A failed"; update B fails the next day; no alert. Putting Title and Message into the shared tracker would repost disk and CPU alerts at every check, because their messages carry changing numbers.
- **Fix:** Track the message only for the windows-update key, not in `LevelTracker` for all.
**Effort:** small. **Recommendation:** Yes (small, keep it to that key).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5b (bar, menus, windows UI), branch claude/review-b5b-ui.

### 3541. Fixed colours instead of theme keys: screen picker and alert stripes (08.15, 11.11)
- **What:** `RemoteExtrasDialogs.cs:39, 114-122` use literal colours (`#3C5F86`, `#233D59`, `White`, grey ARGB); the picked colour is fixed to Metal Light's steel blue. `AlertItem.cs:40-44` and `ClockVisuals.cs:221` use fixed hex values for alert stripes.
- **Why:** The picker looks the same in Metal Light and dark themes and ignores the accent. The yellow stripe on a light Metal Light panel is faint (contrast not seen by the verifier). Rule: design.md section 5 / checklist point 4 (colours from theme keys); there is no alert-specific colour rule. Corrected by the verifier: the picker does get hover, focus and press from the shared Button style (`MachinesDialogs.cs:504, 560`, `Default.xaml:755`), so only the literals are wrong.
- **Fix:** Replace the literals with theme keys (`RodaAccent`, `RodaBarRise`, `RodaBarLine` for the picker via `SetResourceReference`; `RodaAlertGreen/Yellow/Red/Blue/Neutral` with the current values as defaults).
**Effort:** small. **Recommendation:** Yes (rule 5, small).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 5b, branch claude/review-b5b-ui: screen picker and alert stripes use theme keys. ClockVisuals.cs:221 is the clock's red second hand, not an alert stripe, so it was left. Yellow stripe contrast on Metal Light not looked at. Left: decision 3814 (yellow stripe on Metal Light, looked at by eye).

### 3542. Smaller bugs and risks in the panel (12.15)
- **What:** Seen and true: `ToastWindow.cs:62` uses `Screen.PrimaryScreen`; `:46-47` a click closes while `_timer` keeps running; `WindowsToastAlerts.cs:52, 75-80` the `Ended` handler is never removed and an in-flight poll can run after `Stop`; `ToastBanners.cs:43` writes the registry before `Save()` at 45; `StartupTurnOff.cs:163-203` `Undo` has no `default`. Not proven: `StartupList.cs:84` `ToDictionary` on duplicate ids; `StartupTurnOff.cs:86, 115, 173` `data.ToString()` for binary values (would store "System.Byte[]"); what a later `Close()` on a closed `ToastWindow` does.
- **Why:** Each is a small wrong-behaviour risk on a rare path. The unproven ones are marked.
- **Fix:** As stated per line in `findings\part12.md` section 12.15; fix the proven ones together and check the others first.
**Effort:** medium. **Recommendation:** Later (rare paths; part unproven).
**Answer (the owner, 17 Dec 2026):** Later.

### 3543. A window that "will not take its size" is given up on for good after three corrections (13.7)
- **What:** `FeatureDesktopHost.Placing.cs:52` resets `Tries` only when the target changes; `:54` `continue`s when the window is in place without resetting; `:55` `++p.Tries > 3`. `Tries` counts every time the window is found off, so over a session it passes 3.
- **Why:** a window that resizes itself three times over a long session (a dialog, a game going windowed, a Terminal after a font change) is corrected three times in all, then left wrong until the layout changes.
- **Fix:** `if (!off) p.Tries = 0;` before line 54.
**Effort:** small. **Recommendation:** Yes (one line).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3544. Console game: a second Play click during start launches another ares (13.9, double start)
- **What:** `FeatureDesktopHost.Consoles.cs:284` `_ = PlayConsoleGame(owner, g);`. `_consoleRun` is set only in `Started` (`:360`), after `await AresLauncher.StartAsync` (`:322, :333`), so the guard at `:289` does not hold while starting.
- **Why:** a double click on Play, or Play on two games, starts two ares sessions.
- **Fix:** set a `_starting` flag before the await and clear it when start ends. (The "errors are lost" half is in the run cards.)
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3545. Cancelling the web page dialog during the name check still changes the saved page (13.10)
- **What:** `WebPageDialog.cs:152-156` writes `_page` fields, then `DialogResult = true`. `Resolves` can await up to 3 s per guess (`:127-134, :172`), and Cancel (`IsCancel`, `:78`) is not blocked while `_checking`. The Change path passes the live page (`Web.cs:410-414`, `FeatureDesktopsPage.cs:287-289`); the Add path passes a new `WebPage` (harmless). Only for bare host names (`BareHostToCheck != null`, `:122`).
- **Why:** the cancelled change stays in memory and is saved by the next `Save()` (any layout click); the page window does not follow it.
- **Fix:** edit a copy and copy back on OK, or check a closed flag after each await.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3546. Back/Reload on a browser-app page sends keys without checking the foreground window (13.11)
- **What:** `FeatureDesktopHost.Web.cs:319-327` `SetForeground` then `keybd_event` Alt+Left or F5 with no check.
- **Why:** if Windows refuses the foreground change, the keys go to whatever has focus (a document, a game, Roda's own bar).
- **Fix:** check `GetForegroundWindow() == o.BrowserWindow` before sending, or use `SendInput` after a short wait.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3547. Rooms settings: changing a room's kind does nothing in RodaPE (13.15)
- **What:** `FeatureDesktopsPage.cs:188-190` `else _host.SetKind` is inside `#if !RODAPE`; `SetKind` (`FeatureDesktopHost.Web.cs:455`) is inside `#if !RODAPE` (`:10-469`). Under RODAPE `IsBuilt` covers Media and Games (`FeatureDesktopHost.cs:572`), so both are listed (`:181`) and picking one on an existing room runs `Fill()` only. Whether the page is shown in RodaPE was not checked.
- **Why:** in RodaPE the Kind box offers a choice that is ignored and snaps back.
- **Fix:** move `SetKind` out of the `#if`, or hide the box in RodaPE.
**Effort:** small. **Recommendation:** Yes (check first that the page is shown in RodaPE).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Not built: the Rooms page is not shown in RodaPE (its tab is inside #if !RODAPE), so the card's premise fails.

### 3548. ParseHostPort cuts an unbracketed IPv6 address at "::" (14.4)
- **What:** `src/Roda.Machines/QuadrumLauncher.cs:119-126`: `IndexOf("::") > 0` takes the text before it as host and the number after it as port (meant for `host::5902`). `fd7a:115c:a1e0::1` becomes host `fd7a:115c:a1e0`, port 1. Tests (`QuadrumTests.cs:15-20`) cover only IPv4 forms and `[::1]`. Reach is narrower than first said: `TailscalePeer.Address` (`Tailscale.cs:26`) prefers `DnsName` and the IPv4 100.x comes first, so it bites a bare IPv6 address typed into a computer's address, or a peer with no DNS name and IPv6 first. Callers: `MachinesService.cs:737, 777, 842`, `Launchers.cs:431`, `WakeOnLan.cs:75`.
- **Why:** Roda connects to the wrong address with no error.
- **Fix:** take the `::` form only when the left part has no `:`; add tests with `fd7a:115c:a1e0::1` and `2001:db8::`.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3549. Two threads share plain Dictionaries and Lists in the machines code (14.6, 14.13)
- **What:** `MachineAlertRule.cs:49-50` plain Dictionaries; `NoteRequest` writes (`:53`) from action threads (`MachinesService.cs:428, 444, 472, 557, 571`) while `Update` reads, writes and removes (`:63-86`) on the refresh thread (`:175`). `Update` does not enumerate either dictionary, so there is no "collection modified" error; the risk is a lost or corrupted entry. `RefreshNow` guards re-entry (`:117`). Separately `MachinesStore.cs:128-142` `Update` changes `Data` under `_lock` while `RemoteMachines` (`:165-171`) and `FindGateway` (`:160-163`) read without it; `MachinesService.cs:160` copies `QemuFolders` inside a `catch { }` (`:163-165`) but `:166` `Store.RemoteMachines()` is not caught.
- **Why:** rare lost alert state; a save at the moment of a refresh can drop all QEMU machines for one reading or abort that refresh.
- **Fix:** one `lock` in `NoteRequest` and `Update`; take `_lock` in `RemoteMachines` and `FindGateway`, and copy `QemuFolders` under it.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3550. One program with a bad JSON answer hides all containers for that refresh (14.11)
- **What:** `Containers.cs:73, 86, 92` `JsonDocument.Parse` unguarded in `FromEngineApi`/`FromCli`; `Read` (`:206-243`) has no try/catch; the caller (`MachinesService.cs:140`) swallows everything and leaves the lists empty. A Docker Desktop that answers with an error body does not reach the parser (`Get`, `:284-288`, uses `GetStringAsync`, which throws on a non-success status and is turned into null). What can reach it: a 200 answer that is not an array (`EnumerateArray` throws), or a `{`-line or wslc output that is not valid JSON.
- **Why:** all containers of all programs vanish from the menu for that refresh, and `NoteDockerDesktop` is skipped.
- **Fix:** parse each program in its own try/catch (`JsonException`, `InvalidOperationException`) in `Read`.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3551. Moving the Roda folder aborts when a top-level entry is unreadable, and rollback can hide the first error (15.2, move part)
- **What:** `src/Roda.Places/RodaFolderMove.cs:168` puts every top-level entry in `entries`. `CopyTree` (`:253-256`) skips only unreadable children, so an unreadable top-level entry makes `CopyProtectedAccess` (`:282`) or `EnumerateFiles` throw and `made` is deleted (`:211-215`). Another account's folders are normally children below Home, and `skip` covers those (`:198, :255, :217`). The same-drive path is a rename (`:181`); the claim that it fails the same way is dropped. The rollback loop (`:187-191`) can throw and hide the first error.
- **Why:** the whole move rolls back, and the message may name the rollback error, not the real one.
- **Fix:** filter unreadable top-level entries out of `entries`; wrap the rollback so the first error is kept.
**Effort:** medium. **Recommendation:** Later (narrow case).
**Answer (the owner, 17 Dec 2026):** Later.

### 3552. Board CSV import throws on two equal or empty header cells and lets an empty Title blank a card (15.7)
- **What:** `src/Roda.Board/BoardCsv.cs:39-40` `ToDictionary` over header names throws on two equal names, so two empty trailing header cells are enough (one trailing comma gives only one empty name and does not throw). `:64` `Set("Title", ...)` writes an empty cell over a real title (only the new-card path goes through `BoardOps.Add`, `:52`).
- **Why:** an Excel-saved file with trailing commas can crash the import; a blank Title cell can erase a title. No test covers either. Whether blanking by an empty cell is wanted (to clear a field) is a design choice.
- **Fix:** skip empty header names; refuse or ignore an empty Title; for other columns decide with you. Add a test with a trailing-comma header.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3553. Title bar pins can be recreated after Stop (15.9)
- **What:** `TitleBarPins.cs:63-76` `Stop` does not clear `_updateQueued`, and `Update` (`:89-118`) has no stopped check, so a queued update runs after Stop and recreates pins and process hooks (`UpdateProcessHooks` `:112, :133`). `SetKeepOnTop` calls `TitleBarPins.Update()` (`RodaBar.xaml.cs:845`); `Stop` is at `:223` when the last bar closes. The window is narrow.
- **Why:** pin windows and hooks that nobody closes.
- **Fix:** a `_starts == 0` guard in `Update` and `QueueUpdate`.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3554. Desktop icons stop listening to settings after the control is moved once (16.2)
- **What:** `DesktopIcons.xaml.cs:74` subscribes in the constructor; `:454-458` `Unloaded` unsubscribes; `:449-452` `Loaded` only starts the bin timer. `DesktopManager.cs:225, 237` clear `grid.Children`, `:316-319` re-create on display change, `:299-302` re-add the same control.
- **Why:** after the first display or DPI change, changing `DesktopLabelPosition` no longer moves the labels until Roda restarts.
- **Fix:** subscribe in `Loaded` (unsubscribe in `Unloaded`).
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3555. Info stamp: system facts stay empty for good when WMI is not ready at start (16.6)
- **What:** `StampReader.cs:124-128` sets `_onceDone = true` after `Try(ReadOnce)`; `Try` swallows everything (`:327-330`) and each part of `ReadOnce` is its own `Try`.
- **Why:** if WMI is not ready when Roda starts as the shell, domain, Windows caption, graphics card, VRAM and core count stay empty until restart.
- **Fix:** set `_onceDone` only when the fields are filled; retry on the next slow read while `_caption == null`.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3556. Overlay state flips even when no overlay opens (16.13)
- **What:** `DesktopManager.cs:55` sets `_isOverlayOpen = value` before `OpenOverlay()`; `:391` `OpenOverlay` only logs when `DesktopWindow` or `DesktopIconsControl` is null (`:417-420`); `:66` raises the change anyway.
- **Why:** the command label says "Close desktop overlay" and the next press does nothing visible.
- **Fix:** make `OpenOverlay` return bool and set the field only after the overlay was made.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3557. Alarms that ran out while Roda was not running are lost silently (16.15)
- **What:** `ClockTimers.cs:120` `_lastPoll = Now()` in the constructor; `:392-397` check alarms only from `_lastPoll`. Timers that ended while Roda was off get "while Roda was not running" (`:371`).
- **Why:** an alarm in between never rings. This could be a decision, not a defect.
- **Fix:** persist the last poll time, or say so on the settings page.
**Effort:** medium. **Recommendation:** Later (may be intended).
**Answer (the owner, 17 Dec 2026):** Later.

### 3558. One non-object JSON file in the job folders hides the whole job list (17.2)
- **What:** `JobQueue.cs:158-161` catches IO, UnauthorizedAccess and Json only; `:169-170` `JsonNode.Parse(json)` then `n?["id"]` throws `InvalidOperationException` for a root that is an array or a number. `FeatureDesktopHost.Ai.cs:159-160` catches `Exception` and sets `FolderMissing = true`; `:185` and `:215` catch IO only. `Rerun` uses `as JsonObject` (`JobQueue.cs:466`), so only malformed JSON there escapes. Test `AFileThatIsNotAJobIsSkipped` (`JobQueueTests.cs:222-228`) has no `[]` case.
- **Why:** one stray file such as `[]` in `queue`, `running` or `done` makes the jobs list say "no dispatcher yet". Needs a stray valid-JSON non-object file.
- **Fix:** treat a non-object root as "not a job" in `Parse`; catch `JsonException` in the two host handlers; add a `[]` test.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5c (Machines, desktops, board), branch claude/review-b5c-machines.

### 3559. Search: results arriving late clear your selection, and a late result can reach a closed list (17.5)
- **What:** `SearchSession.cs:940-942` `SelectFirst` sets `SelectedIndex = -1`, called at the end of `ShowFileRows` (`:718`); results come from the async call at `:139-145`. The early-Enter path (`:905-923`) clears `_rows` without `_generation++` (only `:83, :93, :114` change it), so a late result from an earlier query still goes to `ShowFiles` (`:143-144`).
- **Why:** pressing Down while the file search runs (about 400 ms) loses the choice, and Enter opens "Show all". Late rows can be appended after the window closed.
- **Fix:** keep the selection if the user moved it; bump `_generation` on close and on Enter.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3560. AiSessions evicts by time of last state change, not last contact (17.7)
- **What:** `AiSessions.cs:77-79` evicts by `Since`; `:89` `if (old == m.State) return null` runs before `s.Since = now` (`:91`), so an unchanged state never refreshes it. The doc at `:41` says "the one heard from longest ago". `NameFor` (`:107-113`) keeps a stored name that is not the fallback.
- **Why:** with more than 32 sessions a long-running active session is evicted first.
- **Fix:** track a `LastSeen` stamp and evict by it.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3561. Virtual desktop Switch always says "done", ignoring SendInput, and sleeps on the UI thread (17.8)
- **What:** `Backends.cs:247-259` `Switch` always returns true after the loop; `PressWinCtrl` ignores `SendInput` (`:274`) and `Thread.Sleep(60)` per step (`:256`); `DesktopMenu.cs:274` calls `_service.Switch` from a click handler. `DesktopService.Try` (`:253`) re-reads the real state, so the menu shows the true state; only the returned bool and `/ctl switch` (`ControlCommands.cs:404`) are wrong.
- **Why:** with an elevated foreground window nothing switches (UIPI) and the call still says success; each step stalls the bar 60 ms.
- **Fix:** check the return of `SendInput` and return false; move the waits off the UI thread if it matters.
**Effort:** small. **Recommendation:** Yes (the bool part; the sleep is minor).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 5a, branch claude/review-b5a-core: Switch returns false when SendInput fails. The 60 ms sleeps on the UI thread stay (the card calls it minor). Left on purpose: moving the 60 ms sleeps off the UI thread makes Switch async across about 8 callers; the card calls it minor.

### 3562. AiHub.WatchProfiles may never watch a folder created later (17.9)
- **What:** `AiHub.cs:42-46` returns when the folder is missing or there is no `SynchronizationContext`; the `Profiles` getter calls it once (`:26-30`). `SettingsAiPanel.cs:88` calls `WatchProfiles()` again from the "Open" action, so that path retries.
- **Why:** a folder made another way is not watched until restart, so edits to a profile file are not picked up.
- **Fix:** retry when the folder appears (or on next read of `Profiles`).
**Effort:** small. **Recommendation:** Later (narrow; the Open action already retries).
**Answer (the owner, 17 Dec 2026):** Later.

### 3563. Roda.Mcp: ReadLine without a timeout, and TailLog throws when no log folder exists (18.4)
- **What:** (a) `RodaTools.cs:207` `r.ReadLine()` has no timeout (only Connect has one, `:203`). (b) `:225-227`: when neither folder exists `new DirectoryInfo(dir).GetFiles` throws `DirectoryNotFoundException`; the null check at `:229` comes after. `Start()` (`:115`) calls it exactly when Roda did not stay up.
- **Why:** (a) a Roda that accepts the pipe and never answers blocks the tool forever. (b) the error report for a failed start is itself an exception.
- **Fix:** (a) read with a cancellation token or a timed task. (b) return "(no log)" when the folder is missing.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3564. Upstream table's own drift check fails on the current repo (18.9)
- **What:** `dev/upstream-table/programs.json:116` Hosting `6.0.1`, `:133` System.Management `7.0.2`, `:150` System.Text.Json `8.0.5`; the code has Hosting 10.0.0 (`Roda.csproj:132`), System.Management 11.0.1, and `Roda.Common.csproj:18` says Text.Json 8.0.5 is gone. `packages_known` (`:6-25`) lacks Markdig, Microsoft.Web.WebView2, Registry, QRCoder, ServiceController and ModelContextProtocol (`update.py:111` scans every `.csproj`). The "warning on every run" is from reading `update.py:113-137`, not a run.
- **Why:** real drift warnings cannot be told from the noise.
- **Fix:** update the tokens and the known list; add rows for the six new packages.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3565. Dispatcher prototype: one bad queue file stops the queue; job arguments with spaces split (18.11)
- **What:** (a) `dispatcher.ps1:51` `ConvertFrom-Json` is unguarded; the catch at `:76` ends the tick, so later jobs never start. `enqueue.ps1:31` writes the queue file in place with `Set-Content`. (b) the dispatcher quotes its own arguments (`:67`); the real case is `runjob.ps1:21-22`, `ArgumentList = $a` (array of job args), which Windows PowerShell 5.1 joins unquoted. Read, not run. (c) `dispatcher.ps1:36` checks only the process name for "alive", so a recycled PID passes.
- **Why:** (a) a stuck queue with only a log line; (b) jobs in folders with spaces fail; (c) a lost job shows as running.
- **Fix:** parse each file in its own try/catch and move bad ones to `done` as failed; write queue files to a temp name then rename; quote arguments with spaces in `runjob.ps1`; compare the process start time as well.
**Effort:** medium. **Recommendation:** Later (it is a prototype under docs/).
**Answer (the owner, 17 Dec 2026):** Later.

### 3566. Git hooks check the working tree, not what is committed or pushed, and pre-commit hides the errors (18.14)
- **What:** `.githooks/pre-commit:8` sends all output to `/dev/null` and prints only the exit code (`:11-12`). Both hooks build and test the working tree (`pre-commit:8`, `pre-push:21, 31`), not the index or the pushed ref. `pre-push` prints error lines only for the test run (`:35`); a failing publish (`:21-25`) prints none.
- **Why:** `git commit -p` or a dirty tree passes or fails on files not in the commit; a failing hook says only "run dotnet build".
- **Fix:** print the last error lines in `pre-commit` and in `pre-push`'s publish step. Running from `git stash --keep-index` or a worktree is optional.
**Effort:** small. **Recommendation:** Yes (the error tail is the useful part).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 5a (core and shell), branch claude/review-b5a-core.

### 3567. Installer: four Roda.exe calls wait without a time limit (18.15)
- **What:** `Installer/Roda.nsi:184, 205, 407, 412` use `ExecWait '"$INSTDIR\Roda.exe" ...'`; other helper calls use `nsExec::Exec /TIMEOUT=...` (`:162, 334, 356`). No evidence in the repo that any of them can hang.
- **Why:** if one hangs, setup or uninstall never finishes.
- **Fix:** `nsExec::Exec /TIMEOUT=30000` at `:184, :407, :412` (result not used). At `:205` the exit code is read from `$0` after `ExecWait`; `nsExec::Exec` pops the result instead, so use `Pop $0` and test it (a failure returns "timeout" or an error word, still different from "0").
**Effort:** small. **Recommendation:** Later (no hang seen).
**Answer (the owner, 17 Dec 2026):** Later.

### 3568. Test-RodaShell.ps1 has no check that it runs in a VM (18.19)
- **What:** `dev/vm-shell-test/Test-RodaShell.ps1:413, :422` `Stop-Process` on Roda; the header (`:8-9`) says round Z signs out, restarts, shuts down. But every check shows what it will do and waits for "Enter = go, S = skip, Q = stop" (`:441-446`); end-of-session checks are marked red "This one ends or changes the session" (`:443`); `-NoEndChecks` skips round Z (`:26, :432`).
- **Why:** run by hand on a real PC it could kill the shell Roda, but each step asks first. Whether Explorer's taskbar stays hidden afterwards is not shown by the file.
- **Fix:** an optional refusal unless the machine model is virtual.
**Effort:** small. **Recommendation:** No (every step already asks, end steps are marked).
**Answer (the owner, 17 Dec 2026):** No.


## 6. Questions on how far the standard reaches

### 3569. Do the on/off switch and button rules cover menus like Programs and Settings? (08.14)
- **What:** flyout-template.md:51 says "Something that is on or off is a switch, never a button". Its scope (line 16) is things that open from a rail button or menu-bar icon. The Programs menu draws on/off choices as buttons (Open source; Groups / A to Z). The text does not say whether the Programs and Settings menus are covered. The reviewers also assumed the button rules (not the flyout-only rules) reach them (08.3, 08.4).
- **Why:** There is no defect to fix until you decide. If yes, the Programs menu is inconsistent with the rest of Roda; if no, the template should say so.
- **Fix:** If yes: `RodaSwitch` for Open source only and a segmented control for Groups / A to Z. If no: add one line to flyout-template.md saying menus are out of scope.
**Effort:** small. **Recommendation:** Yes (apply the switch rule there; one answer settles 08.14 and the scope of the flyout rules for 09.7).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Not built in batch 4: no change yet; Programs and Settings menus are not covered by the switch rule in the code.

### 3570. Is the Meter pop-up a flyout, and should it open on click? (09.7)
- **What:** `MeterMenu.cs:55-62` draws its own `Border` card (width 260, `SearchTitleBackground`/`SearchResultBackground1` brushes), opens on a 350 ms hover (50-52, 104-116), and a click starts Task Manager (49). It closes on `button.MouseLeave` (51) and holds only text. It is not in the flyout list of flyout-template.md lines 16-19, which predates 3181A. The rule "no flyout opens on hover except the Clock card" (line 69) would apply if it is one.
- **Why:** If it is a flyout it breaks the frame, width and keyboard rules (flyout-template.md; design.md section 9). If it is not, nothing is wrong.
- **Fix:** If yes: move it to `FlyoutFrame` with click-open (keep hover as an extra) and put the Task Manager action in a foot `FlyoutButton`.
**Effort:** medium. **Recommendation:** Later (low harm; decide first whether the Meter is a flyout).
**Answer (the owner, 17 Dec 2026):** Later.

### 3571. Should Install mode ask before installing what is ticked? (08.11)
- **What:** `ProgramsMenu.Install.cs:126-149` starts the install at once. The ticks are visible in the rows and the button shows the count (`_installStatus`). Uninstall asks with a list (`ProgramsMenu.xaml.cs:463-520`). A heading click ticks a whole box (160-173, `TickOffers`).
- **Why:** One click on a heading plus "Install N programs" can install dozens of programs. No written rule is broken; it is a design call.
- **Fix:** One confirmation listing the count and the first names before the run, as Uninstall does.
**Effort:** small. **Recommendation:** Later (your call; no rule broken).
**Answer (the owner, 17 Dec 2026):** Later.

### 3572. Do the flyout rules cover the window list and Switch popups on the window bar? (15.6, parts e and f)
- **What:** the window list and Switch popups are bespoke DecoBorder popups (width 460, MaxWidth 836, not 380 DIP; `RodaBar.xaml` Switch popup `~453-490`, `listPopup` `~492-514`), not `FlyoutFrame`/`FlyoutTitleStrip`/`FlyoutRow`/`FlyoutButton`. Reopen guards are local (`_popupClosedAt`, `_switchClosedAt` 300 ms, `ToggleWindowList` 1 s). Entries are `AccessibleBorder` (`:137, :305, :353`): no Tab focus, no focus or disabled state. `docs/flyout-template.md` names its flyouts (Wi-Fi, Bluetooth, Volume, ..., rail right-click menus) and does not name these two popups. The same scope question applies to the Jobs list (13.2), and to the Programs and Settings menus.
- **Why:** if the rules apply, keyboard and screen-reader users cannot reach list rows; if the window bar is exempt, design.md should say so.
- **Fix:** Yes = apply the flyout template to these popups (large). No = record in design.md that the window bar popups are exempt.
**Effort:** large. **Recommendation:** Later (decide the scope first; a note in design.md is small).
**Answer (the owner, 17 Dec 2026):** Later.

### 3573. Does the info stamp need a visible Copy button? (16.10)
- **What:** `InfoStampService.cs:557-558` "Copy all" and "Copy this row" exist only in the right-click menu; no `AutomationProperties` appears anywhere in the InfoStamp folder. design.md:342 is about the panel button and section 12 point 6 is about new buttons; a desktop overlay stamp is not clearly covered.
- **Why:** a keyboard or screen-reader user cannot copy the stamp.
- **Fix:** Yes = add a "Copy" button on the stamp's settings page. No = accept the menu as decided.
**Effort:** medium. **Recommendation:** No (a desktop overlay is not clearly in the rule; revisit if you want it).
**Answer (the owner, 17 Dec 2026):** No.

### 3574. Should clipboard history stay on by default, in plain text, for 30 days? (17.10)
- **What:** defaults: history on (`Settings.Clipboard.cs:6`), 30 days (`:36`), four excluded names (`:51`). `ClipboardPrivacyFilter.cs` honours the Windows flags and the list. The list is editable in Settings (`SettingsClipboardPanel.cs:91-95`, applied at `ClipboardService.cs:95-106`). A secret copied from a browser is stored.
- **Why:** a policy choice, not a defect. No sign in the files whether it was decided.
- **Fix:** Yes = shorter default retention for browser copies, or a visible indicator. No = keep the defaults. (The two copies of the default list, `ClipboardModels.cs:69-75` and `Settings.Clipboard.cs:51`, are in the tidy card for part 17.)
**Effort:** medium. **Recommendation:** No (the list is editable; ask only if you want a stricter default).
**Answer (the owner, 17 Dec 2026):** No.


## 7. Repo and code rules

### 3575. Old "taskbar" words in 16 of 17 translated tables, and mixed English spellings (02.3)
- **What:** `Language.cs:170, 224` (English "Window bar") against pt_BR `434, 483`, fr_FR `779, 807`, sv_SE `625, 653` still saying "taskbar"; en_US `65, 72, 98-100, 162-163` still "Taskbar", "Log Off", "Task View". design.md section 3 lists "window bar", not "taskbar". The reviewer's `:290` ("centre of the screen") is valid, and `:300` is `sKeys_ActionCentre`, whose text is "Open the status panel" (only the key name says Centre). The "Center"/"Behavior" spellings at `:172` and `:215` are real.
- **Why:** a French user sees "taskbar" words for Roda's own bar, while English says window bar. Rule: words rules, design.md section 3.
- **Fix:** update these keys in the 16 tables or delete them so they fall back to English/texts.json; fix the English strings at 172 and 215 (and the four en_US lines).
**Effort:** medium. **Recommendation:** Yes (words rule).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3576. Visible words built with `+` (language tables cannot find them) (05.8, 04.10 first part, 06 nit)
- **What:** `SettingsAiPanel.cs:72` (`"Not read: " + problem`), `139` (`"Connect " + p.Name`), `285/295-299`; `SettingsClockPanel.cs:292`; `SettingsMenuBarPanels.cs:159`; `BoardWindow.xaml.cs:214, 252, 388, 392, 406-407, 412` (for example `Text("Imported:") + " " + n + " " + Text("added")`); and `SomeWindow.xaml.cs:143` (`connected + " " + Text("connected")`). The ":233-ish text" in the 04.10 finding has no text at that line; ignore it. No "Connect {0}" entry found in texts.json.
- **Why:** rule: design.md section 7 (the pieces are looked up one by one, so a Norwegian sentence order cannot be made).
- **Fix:** `$"Connect {p.Name}"` and one table entry per sentence with `{0}`.
**Effort:** small. **Recommendation:** Yes (written rule).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3577. Change board and its command compile into RodaPE although marked "Desktop build only" (04.10 second part)
- **What:** `BoardWindow.xaml.cs:1` and `OpenChangeBoardCommand.cs:11` say "Desktop build only", but `Roda.csproj:60-72` removes the other desktop-only windows and commands for RodaPE and not these two (`Program.cs:206` registers it).
- **Why:** RodaPE compiles an unused window with a `SaveFileDialog`; the comment is untrue.
- **Fix:** add the two files to the RodaPE `Compile Remove` list, or drop the claim.
**Effort:** small. **Recommendation:** Yes (pick one, one line).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3578. Literal colours and sizes in code-built Settings UI (05.6)
- **What:** `HistoryKeyWindow.cs:88-89` (`0x8A,0x64,0x10`, `0xE8,0xA3,0x3D`), `137/142` `Brushes.SteelBlue`, `213` `Firebrick`/`Gray`; `SettingsHistoryKeyPanel.cs:63-69`; `SettingsAiPanel.cs:52,72,133-135,324-325,335`; `SettingsMenuBarPanels.cs:390`; `SettingsSpokesPanel.cs:128,133`; Height 24/26 at `SettingsAiPanel.cs:57,305,307`, `SettingsInfoStampPanel.cs:176`, `SettingsSpokesPanel.cs:419,422`, `SettingsUI.xaml:496`. The `Brushes.Black` remark is minor (only if `SettingsText` fails to resolve).
- **Why:** rule: design.md section 5, "never from a literal in a control".
- **Fix:** add status keys (good, warning, bad, link) to `Default.xaml` and use `SetResourceReference`; drop the fixed `Height` and let `RodaDialogButton`'s `MinHeight=26` size the buttons.
**Effort:** medium. **Recommendation:** Yes (written rule; mechanical).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6a, branch claude/review-b6a-dead: literal colours and sizes replaced by theme keys (five new status colour keys). Not converted: the translucent row colours in SettingsSpokesPanel. Button heights after dropping the fixed sizes not looked at. Leftovers PR #407: translucent row colours use theme keys; decision 3815 (opaque hover background).

### 3579. Scroll thumb: literal colour, new brush and pen on every render (02.5)
- **What:** `MenuBoxes.cs:647` `new Pen` and `657` `new SolidColorBrush(Color.FromArgb(0x77,0x80,0x80,0x80))` on every `OnRender`; `InvalidateVisual` at `219` and `598` (every arrange).
- **Why:** rule: design.md section 5 ("colours come from theme keys"). The thumb ignores the theme and allocates while a column menu is open.
- **Fix:** read a theme brush (for example `RodaMuted` with opacity) once and freeze it; cache the pen per `Line` brush.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3580. Small windows built in code copy the Settings look by hand instead of `RodaDialogWindow` (05.7)
- **What:** `AiChangeWindow` (`SettingsAiPanel.cs:290-291`) and `SpokeRemoveWindow` (`SettingsSpokesPanel.cs:402-403`) set Background from the owner by hand; `RodaDialogWindow` exists at `Default.xaml:717` and is used by ClockWindow, MachinesDialogs etc. The hand copies read `SettingsWindowBackground`, the style reads `SettingsContentBackground`. `HistoryKeyWindow`'s `Btn` (`73-78`) uses `RodaButtonStyle`, not `RodaDialogButton`. The finding's "four more copies" lists only two windows.
- **Why:** duplicate code and a second look.
- **Fix:** use the style as stated and share one OK/Cancel row builder; first check that the two background keys give the same look.
**Effort:** medium. **Recommendation:** Later (look change needs a check; best done with the dialog button card).
**Answer (the owner, 17 Dec 2026):** Later.

### 3581. The Label-in-CheckBox pattern and the two SmallButton helpers are copied (05.9)
- **What:** `Content = new Label` appears 23 times across the Settings panels (not "about 30"); the two `SmallButton` helpers differ (`SettingsAiPanel.cs:55-60` Height 24; `SettingsMenuBarPanels.cs:51-56` MinWidth 26). `enumStringConverter` (`SettingsUI.xaml:21`) is declared and used nowhere, and its `ConvertBack` returns a string, so the reviewer's "bind the radio groups with the existing converter" would not work as is.
- **Why:** duplicate code (repo rule: copies of the same behaviour get shared).
- **Fix:** share the `Tick` and `SmallButton` helpers; drop the converter idea. A radio-group rewrite is a separate, larger change.
**Effort:** medium. **Recommendation:** Later (large rewrite, little effect; the helpers alone are a fair start).
**Answer (the owner, 17 Dec 2026):** Later.

### 3582. Dead and defensive code in Common, MessageBox and the app shell (02.7, 03.6, 05.13)
- **What:** (02.7) `LogSeverityExtensions.cs:9-16, 50-53` `ToLogLevel(this ManagedShell...LogSeverity)` has no caller (the two calls are on Roda's own `LogSeverity`); `ManagedShellLogger.cs:47-52` `GetCategoryPrefix(string category)` ignores its parameter; `TextsFile.cs:142/174` a stray `{ }` block and `169-171` an empty `catch` (cannot trigger by reading, not proven for every key); `ManagedShellLoggerProvider.cs:36-37` `_fileLog` assigned before `Open()`, `:32` subscribes, `:213-218` never unsubscribes or disposes `_settingsChangeToken`. (03.6) `RodaMessage.xaml.cs:335-338` `IsModal` reads a private WPF field by reflection; every entry point ends in `msgDialog.Show()` (`131,166,200,217,240,278,331`) and nothing calls `ShowDialog`. (05.13) `RodaApplication.xaml.cs:75` `GaveUpExitCode` beside `ExitCodes.GaveUp` (`ExitCodes.cs:15`, line 210 uses the copy); `_settings = settings` twice (46, 64); `_commandService` twice (`SettingsUI.xaml.cs:66, 120`); `dir != null` after `new` (`893-895`); finalizer-only `Dispose(bool)` in `RodaApplicationThemeService.cs:555-588`; two "Default" constants (23-24); a TODO block `ShellHotKeyService.cs:106-110`. NOT part of the cleanup: the `try/catch` around `options.CurrentValue` (`FirstRunService.cs:32-40`, `RodaApplication.xaml.cs:239-246`); `CurrentValue` can throw on a failed binding, so it is not shown to be dead.
- **Why:** rule: no dead code, no defensive code for cases that cannot happen; two copies of an exit code can drift.
- **Fix:** delete the dead items; use `ExitCodes.GaveUp`; delete `IsModal` and the `DialogResult` branches (each handler becomes `Close(); ResultCallback?.Invoke(x);`); use the parameter or drop it; assign `_fileLog` after `Open()` succeeds; unsubscribe in dispose.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6a, branch claude/review-b6a-dead: the empty catch (ArgumentException) in TextsFile.cs is kept, because the card says it is not proven for every key. Leftovers PR #405: the empty catch in TextsFile.cs is gone, with a test over every language.

### 3583. Dead files in Roda.Common (01.13, 01.14)
- **What:** (01.14) `Helpers/TypeHelper.cs`, `Helpers/EnumUtility.cs`, `Helpers/EventHandlerHelper.cs` and `DragDropHandler.cs` have no callers (grep finds only their own declarations); `DragDropHandler.cs:11,43,45` are commented-out lines and its handlers are never removed (20-21). `DisplayString.Translate` (`DisplayString.cs:88-92`) is NOT dead: used by `PartSignature.cs:40,54,56`, `SpokeList.cs:55`, `Search.xaml.cs:98`, `MachinesMenu.cs:40` and more; it differs from `AutoTranslate.Text` (`AutoTranslate.cs:53`) only by an early return on empty. (01.13) `Icon.PowerButton` styles at `Icons/Thin.xaml:41-62` and `Icons/Colour.xaml:15-34` are the only hits for `PowerButton`; not in `IconSets.cs:27-30`. The Thin copy has its own hover/press and `Focusable=False`.
- **Why:** rule: no dead code.
- **Fix:** delete the four files and both `Icon.PowerButton` styles; leave `DisplayString.Translate` (folding it into `AutoTranslate.Text` is a separate change).
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3584. Dead "dynamic desktop" code kept alive by a setting that is always false (03.5)
- **What:** `Settings.cs:174-182` is a property with an empty setter. `SettingsFile.cs:15-20` uses `IgnoreReadOnlyProperties = true`, so the get/set property is written as `false` into every file. Readers at `Desktop.xaml.cs:241,244`, `OpenLocationCommand.cs:57,116,122`, `StacksContainer.xaml.cs:248`, `StacksScroller.xaml.cs:87` all gate on it. The `Navigate*` methods have callers only in `Desktop.xaml.cs:241,244` (dead branches); `NavigateTo` (`DesktopManager.cs:307`) is live.
- **Why:** rule: no dead code; the setting is written into every settings file for nothing. The comment says old files are read "without error" through it, but System.Text.Json skips unknown keys by default and no `UnmappedMemberHandling` is set (grep), so removing it is safe.
- **Fix:** delete the property and the `if` branches (keep the `else` side); cut `NavigationManager` down to what `DesktopManager` needs; keep `NavigateTo` and `CurrentItem`.
**Effort:** medium. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3585. Dead code in SupportingClasses, WindowsThemeColorManager and Default.xaml (06.11)
- **What:** grep over the whole repo finds no user of `ExePath` (SupportingClasses; the hit in `dev/Roda.Mcp` is a different method), `DateTimeValidationRule`, `FilePathValidationRule`, `IntegerValidationRule`, `WindowsThemeColorManager` (only `docs/shell-gap-analysis.md:187`); `enumStringConverter` and `invertBoolConverter` are only declared (`SettingsUI.xaml:21-22`). In `Default.xaml`, `RodaCalendarStyle`, `TaskListStyle`, `RodaTaskListButtonStyle`, `RodaTaskListPopupStyle`, `TaskThumbCloseButton`, `ProgramsMenuButton`, `ProgramsTabControl` have no reference at all; `RodaCalendarItemStyle`, `RodaCalendarDayButtonStyle`, `RodaCalendarButtonStyle` and `ProgramsTabItem` are referenced only inside that dead chain; `Light.xaml:104` `DisabledColor` has no user because `Default.xaml:3803,3808` resolve the local key at 3563.
- **Why:** rule: no dead code. The calendar chain is 700+ lines with literal colours. The reviewer said medium; the verifier says low (no run-time effect).
- **Fix:** delete in that order; first do one more project-wide search (including RodaPE-only XAML outside `src`).
**Effort:** medium. **Recommendation:** Yes (large, safe deletion).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3586. The Path parameter loop is copied into eight command classes (04.11)
- **What:** the same `case "Path": if (parameter.value is string _path)` block is in AddStack, CopyFile, DeleteFile, OpenFile, OpenLocation, OpenLocationInWindow, RemoveStack and ShowFileProperties (grep, eight files). They are mostly Cairo-derived.
- **Why:** rule: copies of the same behaviour get shared. Merge cost with upstream is a fair caveat.
- **Fix:** one helper (for example `Arg<T>(parameters, "Path")`) in the Commands namespace.
**Effort:** medium. **Recommendation:** Later (touches Cairo-derived files; little effect).
**Answer (the owner, 17 Dec 2026):** Later.

### 3587. Doc says FlyoutFrame sets the 380 width; the code leaves it to PanelColumn.Fit (01.12)
- **What:** `FlyoutFrame.cs:13-14` ("The width is the popup's") against `flyout-template.md` line 38 ("set by FlyoutFrame, not by ... PanelColumn.Fit") and lines 6 and 8-13 (Fit keeps the 380 width), so the doc contradicts itself. `FlyoutTitleStrip.cs:53-60`: with `ShowClose` the custom End (switch) is dropped; the either/or is already stated in comments (`FlyoutFrame.cs:45-46`, `FlyoutTitleStrip.cs:50`).
- **Why:** a doc that says the opposite of the code.
- **Fix:** correct the doc at line 38. A `throw` is not needed.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 4 (button standard), branch claude/review-b4-buttons.

### 3588. Dead code and unused members (07.13, 09.19, 11.6, 12.6, 12.11)
- **What:** `MachinesMenu.cs:57-69` builds a header (`#if !RODAPE`) that `iconifyLeftSide` (`MenuBar.Centre.cs:128-139`) replaces through `MakeIconButton` (`item.Header = null`, `BarIcons.cs:82-98`). `ToggleCalendarCommand.cs:55-58` returns `ActionCentreHost.Instance?.ToggleMonth()` in the desktop build, so the `_menuExtrasExtension` field (14), the loop (21-23) and its use (60-70) are for the other build. `StripCount` (`AppBarHost.cs:178`), `LineCount` (`AppBarPanel.xaml.cs:213`), `TileCount` (`Android.cs:156`), `PhoneStage` (`Phone.cs:28`) and the panel's `Room` (`Android.cs:25`) have no reader. `Native.cs:19-35` x86 branches and `GetWindowLong32`/`SetWindowLong32`, and in `WindowWatcher.cs` `IsTaskbarWindow` (261) with its externs and constants (268-305) have no caller (keep `GA_ROOTOWNER`, used at 60). `GarrioHistoryAlerts` has only test callers, `WatchFaces.cs:154` `ShadowBlur = false`, and `PanelWindow.xaml.cs:239` `int held = _center.HeldCount;` is never read; `PanelWindow.Rail.cs:323-326` has two stacked summaries. The verifier did not check the duplicate raster loop (`WatchFaces.cs:335` vs `SkeletonFace.cs:193`) or other `Native.cs` callers.
- **Why:** Repo rule: no dead code. 07.13's header is also a second copy of the Machines icon path that can drift from `IconSets.Machines`. `GarrioHistoryAlerts` is kept for the coming SoMe room, so that one is your call.
- **Fix:** Delete them (07.13: lines 57-69; 09.19: wrap in `#if RODAPE`; 12.6: call `GetWindowLongPtrW`/`SetWindowLongPtrW` directly). Leave `GarrioHistoryAlerts` until you decide.
**Effort:** medium. **Recommendation:** Yes (confirmed unused code).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3589. Duplicate code: dialog rows and SetupAPI declarations (07.14, 09.17)
- **What:** `MachinesDialogs.cs:620` is a local `Row(int r, string label, FrameworkElement content)`; `DialogRows` rows are used at 162-188. Other copies (1198-1210, 1322-1340, Qemu and WineDroid windows) were not opened. SetupAPI is declared twice: `BluetoothBatteries.cs:81-107` and `DriverFinder.cs:172-194` (`SetupNative`). `WindowsClipboardInterop.cs:71` `GetOpenClipboardWindow` has no caller; `ClipboardWrite.cs:21, 34` has its own private copy.
- **Why:** Repo rule on copies of the same behaviour; the two SetupAPI sets can drift.
- **Fix:** Use `DialogRows` in the three Machines windows. One shared `SetupApi` class. Delete the dead import (check `ClipboardWrite.DescribeLockHolder` first).
**Effort:** medium. **Recommendation:** Yes (small tasks; do the dead import now).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6a, branch claude/review-b6a-dead: not built: the Citrix window and the other local Row copies are not converted. Leftovers PR #405: the Citrix window uses DialogRows; MachinesPanel Row is a different layout and stays.

### 3590. Catches that cannot fire or hide a fault (07.16, 09.18)
- **What:** `ForegroundEvents.cs:56-66`: `SetWinEventHook` returns a handle (0 on failure) and the `catch` never fires for that; `Hooks[i]` is not checked. `Clock.Box.cs:100-113` `FullscreenHere` catch returns false (nothing in the try is documented to throw for a caller error). The other catches listed in the findings (KeyboardLayoutMenu 78-79, converter 197-198, `ClipboardService.cs:197`, `AudioService.cs:198, 208`, monitor 284, 321) were not all opened; the monitor ones guard interop and are reasonable.
- **Why:** A failed hook goes unnoticed; empty catches over managed calls break the repo rule (no defensive code for cases that cannot happen).
- **Fix:** Check for `IntPtr.Zero` and log. Remove only the catches that guard managed calls; keep and log the interop ones.
**Effort:** small. **Recommendation:** Yes (limit to the catches that were opened).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6a, branch claude/review-b6a-dead: only the catches around managed calls were removed; the others were not opened. Leftovers PR #405: the KeyboardLayoutMenu catch removed; COM-cleanup and shutdown catches stay on purpose.

### 3591. Text built with "+" cannot be looked up in the language table (07.15, 09.16, 12.10)
- **What:** `MenuBar.Items.cs:107` `header += " (" + sw.Note + ")"` (106 is interpolated). `+`-built texts also exist at `KeyboardLayoutMenu.xaml.cs:149, 201, 220`, `KeyboardLayoutService.cs:462-465`, `Clock.Menu.cs:131, 183`, `Clock.Box.cs:172`, `ClockConverterWindow.cs:257, 262`, and in the panel at `PanelWindow.Timers.cs:213, 396, 506-507, 519` and `VigilRunnerBridge.cs:96` (396 uses `d.ToString().Substring(0, 3)`). `BarTextsTests.cs:31-48` only flags lines that match its `UiAssignment` pattern.
- **Why:** The note part stays English in Norwegian, and the timer and alarm cards mix languages. Some are values, not words (`Clock.Box.cs:172` dates, `:257` a country and a date), so the real list is shorter. `PanelWindow.Timers.cs:464` is a saved value, so English is right there. How the tables treat a `Run` was not checked. The `Note` itself may already be translated at source (not checked).
- **Fix:** Convert the word-bearing ones to `$"..."` with a table entry each (`header = $"{header} ({sw.Note})"`, "On {0}" entries in nb_NO), use `CultureInfo.CurrentCulture.DateTimeFormat` for day names, and extend the test's keywords (`ShowStatus`, `Line`, `Flash`).
**Effort:** medium. **Recommendation:** Yes (words rule, mechanical).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3592. Dead and duplicated code in Roda.FeatureDesktops (13.12)
- **What:** dead (no caller under src): `WinApi.cs` `ClassName` `:27`, `IsAppWindow` `:37`, `TopWindows` `:44`, `ProgramPath(uint)` `:57`, `MoveTo` `:183`, `Style` `:217`, `TakeTitleBar` `:220`, `GiveTitleBarBack` `:229`, `SetEfficiency` `:239`, `Hook` `:289` (the host has its own twins: `FeatureDesktopHost.cs:862, 206`, `Efficiency.cs:57`, `Frames.cs:44-45, 70-71`). `RaiseFromBehind` is used (`Placing.cs:177`), not dead. Also `FeatureDesktopsPage.Res` (`:90`), `JobsButton.ListForPreview`/`FormForPreview` (`:91, :100`), `FigureReader.Forget` (`ProgramFigures.cs:134`); `Layouts.ProgramArea`/`Arrange`/`Fit` only in tests. Duplicates: `Frozen` helper in six files (AnswerWindow:115, FeatureBar:200, ConsoleLibraryView:130, GameLibraryWindow:190, JobsButton:538, QuotaStrip:37); `Load` in both libraries (`GameLibraryWindow.cs:524`, `ConsoleLibraryView.cs:482`). Stale comments: `JobsButton.cs:196` "Off by default" vs `:215` `IsChecked = true` and ROADMAP.md:1507; `KindPrograms.cs:2-5`; `WebPages.cs:155-157` vs `Decide` (mailto goes `ToBrowser`, other schemes `Stay`). Empty catches: `AnswerWindow.cs:63`, `WebPageWindow.cs:122, 125` (the Games.cs ones were not re-read). The `CaptionBits`/`GA_ROOT` list and Native duplicates were not re-checked.
- **Why:** CLAUDE.md rule: no dead code, shared copies, comments that match the code.
- **Fix:** delete the dead members and the copies; keep one `Frozen` and one image loader; correct the three comments.
**Effort:** medium. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3593. Dead code in Roda.Machines (14.14)
- **What:** `Launchers.cs:453-457` `Remote.Connect(pc, gateway)` has no caller anywhere in src-main; `QemuSnapshots.cs:76` `DiskImageFromQueryBlock` is used only by `QemuTests.cs:346-347` (`Qemu.cs:147` uses `ImagesFromQueryBlock`); `QmpClient.Answers` (`QmpClient.cs:60`) only by `QemuTests.cs:460, 464`.
- **Why:** repo rule: no dead code.
- **Fix:** delete the three and their tests.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3594. Dead surface in AppGrabberService and ApplicationInfo (15.4)
- **What:** `AppGrabberService.cs` `ProgramList` (`:46-66`, interface `:1004`), `NewApps` (`:68, :104`), `programsListProperty` (`:24`) and `ApplicationInfo.Clone` (`ApplicationInfo.cs:462-473`) with its 6-argument constructor have no caller (only a comment at `SearchSession.cs:1007`). `GetInstalledApps` is not dead: `SearchSession.cs:65` passes it to a `StaReader`. The `ProgramList` getter calls `GetApps()` on every read (`:50`).
- **Why:** an expensive rescan hides behind a property nobody calls; dead surface stays in the interface.
- **Fix:** delete `ProgramList`, `NewApps`, the DependencyProperty, `Clone` and the constructor; keep `GetInstalledApps` and its interface line. Dropping the `DependencyObject` base depends on other Dispatcher/GetValue uses, which were not checked.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3595. Unused declarations in RodaBarNative.cs (15.5)
- **What:** `RodaBarNative.cs:23, 32, 35, 36, 53-56, 59-61, 67-68` are declared and not used elsewhere in the file. `GetWindowLong32`/`GetClassLong32` appear only in the `IntPtr.Size == 8 ? ... :` branches (`:45, :48`). `OwnPid` (`:70`, used at `:187`) is claimed to duplicate `WindowInterop`'s (not opened). Whether a 32-bit build is still produced was not checked.
- **Why:** repo rule: no unused members.
- **Fix:** the members are `private`, so grep the file only and delete the unused ones; keep one `OwnPid`.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6a, branch claude/review-b6a-dead: not built: the OwnPid duplicates are not merged. Leftovers PR #405: one OwnPid in the Taskbar project.

### 3596. Info stamp alert texts are glued with + so the language table cannot find them (16.7)
- **What:** real runtime concatenation at `InfoStampService.cs:201` (`+ clean +`), `:231`, `:236-238`. Not real: `:209-210` is two adjacent literals (one fixed sentence), and `ClockSettings.cs:259, 263` are `"\n" + "literal"` constants (the comment at `:254-255` says lines are translated one by one). Rule: design.md section 7 and section 12 point 3. Whether `texts.json` has these sentences was not checked.
- **Why:** these alerts stay English in every language.
- **Fix:** make `:201, 231, 236-238` `$"..."` strings (or one sentence per case) and add them to `texts.json`.
**Effort:** medium. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3597. Dead branches left from the removed dynamic desktop (16.11)
- **What:** `Desktop.xaml.cs:229-247` `RodaDesktopWindow_MouseUp` acts only on `XButton1/2` behind `EnableDynamicDesktop`, which `Settings.cs:178-182` hard-codes to false. `DesktopManager.cs:305-308` `SetPath` is also declared on `IDesktopManager` (`Infrastructure\ObjectModel\IDesktopManager.cs:11`); its only caller is `OpenLocationCommand` (`:57-61, 116, 122`, registered `Program.cs:249`), which is dead behind the same false setting. `StacksContainer.xaml.cs:248` and `StacksScroller.xaml.cs:87` also test the setting.
- **Why:** repo rule: no dead code; the file's own comment (`DesktopManager.cs:209-211`) says the feature is deleted.
- **Fix:** delete the `MouseUp` handler and its XAML attribute, `SetPath`, the interface line, `OpenLocationCommand` and its registration, and the setting checks.
**Effort:** medium. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6a, branch claude/review-b6a-dead: OpenLocationCommand was not deleted (many callers use OpenLocation by name); it was cut down to open-in-window only. Leftovers PR #405 (partly); decision 3810 (remove the dead Settings box and OpenLocationCommand). Built as 3810A (PR 415): the dead Settings box, its setting and OpenLocationCommand are removed.

### 3598. Two copies of the same behaviour in the wallpaper and info stamp code (16.12)
- **What:** (a) the `Alert` with a 5-second retry timer exists in `WheelWallpaperService.cs:204-215` and `InfoStampService.cs:340-351` (signatures differ by a `red` flag). (b) `InfoStampService.cs:363-367` `SetWallpaper` calls `SystemParametersInfo` and ignores the result; `WheelWallpaperService.cs:309-317` `SetOld` logs failure; `WindowsWallpaper.SetBack` (`:302`) is `internal` in the same assembly, and `SetBack(path, null, null)` is the same call.
- **Why:** repo rule: copies of the same behaviour get shared; the stamp's copy hides a failure.
- **Fix:** one shared `Alert` helper and one `WindowsWallpaper.SetBack` call. Part (c), two paste paths (`DesktopIcons.xaml.cs:404-428` vs `Desktop.xaml.cs:741`), was not shown to behave differently on a cut (the second is ManagedShell code); left out.
**Effort:** medium. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3599. Dead try/catch around SetWinEventHook, and a hook handle that is never read (17.13)
- **What:** `DesktopService.cs:73-78` `SetWinEventHook` returns a handle (0 on failure) and does not throw, so the try/catch is dead; `_foregroundHook` (`:76`) is assigned and never read. The other bare catches wrap COM, registry or window calls that can fail, so the "can't happen" rule does not fit them. `ISearchToggle` has one implementer but is used as the cross-assembly type test at `ToggleSearchCommand.cs:69`.
- **Why:** repo rule: no defensive code for cases that cannot happen.
- **Fix:** remove the try/catch; check the handle for 0 or drop the field.
**Effort:** small. **Recommendation:** Yes (this one only).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6a (dead code, words, colours), branch claude/review-b6a-dead.

### 3600. Package versions typed in many files; ServiceController is on 8.0.1 (18.7)
- **What:** no `Directory.Packages.props`. `Roda.Machines.csproj:17` has `System.ServiceProcess.ServiceController` 8.0.1 while Microsoft.Extensions.* is 10.0.0 and System.Management is 11.0.1. The three test packages are typed in 13 `*Tests.csproj` files (not 14); ManagedShell 0.0.374 in 4 projects; System.Management 11.0.1 in 4 projects under src (not 5).
- **Why:** the next bump needs many edits and a missed one gives mixed versions. `dev/upstream-table/update.py` is the only drift check.
- **Fix:** central package management (`Directory.Packages.props`); move ServiceController to the 10.x line or drop it if the framework copy is enough.
**Effort:** medium. **Recommendation:** Later (works today; do it at the next package bump).
**Answer (the owner, 17 Dec 2026):** Later.

### 3601. Projects reference more than they need (18.8)
- **What:** `Network.Tests.csproj:19` references `Roda.MenuBarExtensions` (pulling in FeatureDesktops, ActionCentre, Search.Shell, Machines and more); `Search.Shell.csproj:20` references ActionCentre for a window list (comment `:19`); `ActionCentre.csproj:23` Clock and `:27` Common while `Common.csproj:26` already references Clock. `Roda.csproj:144-151` was not read; "acyclic" and "which logic the tests need" were not checked. The verifier says redundant direct references are harmless; only the Network.Tests and Search.Shell cases cost anything.
- **Why:** an error in an unrelated project stops these tests; build time grows.
- **Fix:** move the tested logic and the window list into small shared projects; drop the redundant references.
**Effort:** large. **Recommendation:** Later.
**Answer (the owner, 17 Dec 2026):** Later.

### 3602. Drive paths from the author's PC in a public repo (18.18)
- **What:** `dev/vm-shell-test/Host-RodaVm.ps1:29, 31` `C:\Code\Roda\publish\x64`, `:33` a scratch folder from the author's PC. CLAUDE.md:37: "Public repository. No drive paths or personal details from the owner's PCs". The guest-side `C:\RodaTest` paths are the VM's and are fine.
- **Why:** breaks the repo's own rule (and the pre-push check).
- **Fix:** `<folder>` placeholders in the examples.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3603. Otium.Engine is not in Roda.sln (18.20)
- **What:** `Roda.sln` has no "Otium" entry (grep count 0); it is referenced from `FeatureDesktops.csproj:43`. Struo also has no sln entry although `build.yml:33` lists Spoke-Struo, but it is not referenced from any src csproj in this tree. Whether Otium has tests is unknown (submodule empty).
- **Why:** any Otium tests would never run in the pre-push and CI `dotnet test src/Roda.sln`.
- **Fix:** add Otium.Engine (and its tests, if any) to the solution like the other Spokes.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.


## 8. Tests

### 3604. AutoTranslateRunTests writes to the developer's real settings.json (04.1)
- **What:** `AutoTranslateRunTests.cs:25,28,63` set `Settings.Instance.Language`; `Settings.cs:19-42` (Instance) and `64-74` (save when `this` is the instance and not initialising) write the real `RodaPaths.SettingsFile`. Only a test that sets a value different from the current one saves (`Settings.cs:81-88`). Not run.
- **Why:** running the tests changes the language in the developer's real Roda settings.
- **Fix:** do not touch `Settings.Instance` in the test: set only `AutoTranslate.LanguageShown` (already set at line 29) or give the test its own `Settings` object; if the language must come from Instance, point `RodaFolder.DataOverride` at a temp folder before first reading Instance.
**Effort:** small. **Recommendation:** Yes (tests must not change real settings).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3605. Tests: nothing covers a hostile job file, the logon-shell switch or the taskbar note (06.16)
- **What:** the reviewer's claim that no test references `StartupAdmin.Execute` is wrong: `VigilTests.cs:296-325` runs turn-off and undo through `StartupAdmin.Execute` with a job file. No test references `StartupAdminLauncher`, `ShellSwitch`, `TaskbarNote`, `W11ppiPanelSwitch` or `RunSetup` (grep over all `*Tests`).
- **Why:** the missing test is the hostile-job one (06.1); the existing test feeds paths through the job file and must be rewritten when 06.1 is fixed.
- **Fix:** after the 06.1 fix, a test that `StartupAdmin.Execute` ignores paths from the job file and refuses a quote in a task name; `ShellSwitch.IsRodaTheShell`/`FollowRoda` against a temporary registry key only if the key path can be injected.
**Effort:** medium. **Recommendation:** Yes (with 06.1).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 1 (security), branch claude/review-b1-security.

### 3606. No tests for the argument checks of the elevated RodaPrograms.exe (15.10)
- **What:** `Roda.Programs.Elevated/Program.cs:25-80` holds `IsValidSource`, `IsValidPackageId`, `TryValidateResultFile` and `TryParse` as `private static` in an `internal static class`; no test or `InternalsVisibleTo` found. `Roda.Programs.Tests.csproj:19` references only Roda.Programs, so it would also need a reference to Roda.Programs.Elevated.
- **Why:** the helper runs elevated and these functions are its only guard; a change could let a path-traversal result file or a bad package id through with no failing test.
- **Fix:** add `InternalsVisibleTo` and a ProjectReference (check an exe can be referenced), then a short table of accepted and rejected arguments in the existing test file.
**Effort:** medium. **Recommendation:** Yes (elevated code with no test).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3607. Test-Uninstall.ps1 does not test the guard that decides what "Yes" deletes (18.5)
- **What:** `Installer/Test-Uninstall.ps1:20` extracts only `un.RemoveFolder` and `un.DropSpokeRecords`. `un.PartsOutside` and `un.MayRemovePart` (`Roda.nsi:638-749`) have no installer test (grep: only docs/ROADMAP.md and `Roda.Common/Spokes/SpokeRecords.cs` mention them).
- **Why:** `un.MayRemovePart` is the only protection against a tampered `parts-outside.txt` (anything running as the user can write it). A change to the `$LOCALAPPDATA\Programs\Spoke-` prefix check or the ".." and separator checks could delete arbitrary folders and no test would fail.
- **Fix:** extract a third function and add cases: `..` in the path, a folder not under `Programs\Spoke-`, a nested folder, a good one.
**Effort:** medium. **Recommendation:** Yes (guards a recursive delete).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3608. Tests: log rotation and the repeated-error filter have none (02.6)
- **What:** no test file in any `src\*Tests*` folder mentions `ManagedShellLoggerProvider`, `RepeatedErrorLogFilter`, `ManagedShellLogger` or `-Backup`. The rotation exists so a second crash on the same day does not wipe the first crash's log.
- **Why:** a failure here loses crash logs; 02.1 is the kind of bug a start-level test would catch.
- **Fix:** with `tmp_path`-style temp folder: three starts keep three backups and a fourth drops the oldest; one for the filter (first line Warning, repeats suppressed unless Debug); one for the start level (02.1).
**Effort:** medium. **Recommendation:** Yes (data-loss path; do it with 02.1).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3609. Tests leave temp folders and show windows, or depend on the machine (04.12, 04.13)
- **What:** `RodaFolderTests.cs:203-208` `Temp()` creates `%TEMP%\roda-folder-tests\<guid>` with no cleanup (confirmed). `StartScreen.cs:56-57` is a WS_VISIBLE topmost popup, created by `LoadingWheelTests.cs:117` at -4000,-4000; `AutoTranslateRunTests.cs:42-47` shows a real window at -3000, Opacity 0. The "tests must not show a window" rule is not in the repo docs the verifier searched. `RodaFolderTests.cs:28-34` compares against `RodaFolder.Chosen ?? DefaultRoot`, so it adapts to the machine (the reviewer's "depends on" is overstated). `GarrioClientTests.cs:308-334` are `RealEngineFact`, skipped unless `RODA_TEST_GARRIO_HOST` is set (`22-27`), with random `Roda/Garrio/test-<guid>` secrets (`76`); `ForgetAccountSecret` (`333`) is not in `finally`, and `Engine.Dispose` forgets only the history key (`109`), so a failing run leaves one account secret.
- **Why:** temp folders pile up; off-screen windows can still flash; a failed real-engine run leaves a secret.
- **Fix:** use the existing `TempDir` class (`SettingsCopyTests.cs:15-20`, deletes its folder) in `RodaFolderTests`; put `ForgetAccountSecret` in `Engine.Dispose` or a `finally`. The window changes (a seam that clears `WS_VISIBLE` in tests) are medium effort; the first two are small.
**Effort:** small. **Recommendation:** Yes (the temp folder and the `finally`; windows later).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6b, branch claude/review-b6b-tests: temp-folder cleanup and the account secret are built. Not built: the off-screen window changes. Leftovers PR #407: StartScreen test shows no popup; AutoTranslateRunTests window sets AllowsTransparency.

### 3610. Tests for the delete, remove and elevated-command decisions (07.12, 08.12, 10.13, 12.16)
- **What:** Existing menu-bar tests are source greps (`BarLookTests.cs:13`, `MenuBarNamesTests.cs:18`, `StatusIconsTests.cs:20`). Corrected by the verifier: `FreeSpaceRules.PeroxideArgs` is already tested (`Roda.ActionCentre.Tests/VigilTests.cs:388`) and `Qemu.DeletionOf` too (`QemuTests.cs:550-572`), so there is no "elevation args" gap. Not found in tests: `CleanAsync` ordering, `MachineActions.ConfirmDelete`, `AndroidRoomService.Remove/ClearData`, `PsLiteral`/`IsSafeConnectionName`, `MenuBarItemSwitches`, `SpokeManager` (private constructor, fixed `RodaPaths.DataFolder`, `SpokeManager.cs:31, 59-62`), the `--target "C:\"` line, a hostile startup-admin job (`VigilTests.cs:294-322`), `WindowsToastAlerts`. `ToastMirrorTests.cs:111-121` already tests `RestoreAll` over an existing note.
- **Why:** A change to Remove/Install ordering, to what Delete asks, or to the quoting of an elevated script can break silently.
- **Fix:** A few tests tied to the fixes: delete asks first and Remove keeps data unless ticked (07.12); Install then Remove leaves no folder and no record, with `SpokeManager` taking the data folder in a constructor (08.12); one `PsLiteral` test (10.13, with 10.2); a `--target` test (12.16, with 10.14/12.5); an `AnyChanged` test for 12.3. The hostile-job test belongs to the 06.1 fix.
**Effort:** medium. **Recommendation:** Yes (add each test with its fix, no separate project).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Not built in batch 6b: the PsLiteral, --target and AnyChanged tests already exist on main; the rest depends on fixes 07.12 and 08.12, which are not built.

### 3611. Tests for the clipboard, keyboard layout and clock glue (09.20)
- **What:** Not found in any `*Tests*` folder: `FindByHkl`, `DescribeHkl`, `InspectClipboard`, `ClockSupport`. Corrected by the verifier: `GreyIcon` (`TrayTextTests.cs:16`) and `NetworkLogic.InfServes` (`NetworkLogicTests.cs:187-193`) are tested. From the rejected 11.12: only the glue in `CheckTimeSyncCore` and the `SetTimeNowAsync` outcomes remain untested.
- **Why:** The layout matching with variant layouts (0xFnnn) is easy to get wrong.
- **Fix:** A few pure tests for `FindByHkl`/`Matches`, a sequence-number guard test for the monitor once 09.1 is fixed, and (if wanted) a pure function for the `CheckTimeSyncCore` decision.
**Effort:** medium. **Recommendation:** Later (no live bug behind it).
**Answer (the owner, 17 Dec 2026):** Later.

### 3612. Roda.FeatureDesktops tests miss the paths that change user windows (13.16)
- **What:** pure logic is well covered. Nothing tests `FoldScreens`/`UnfoldScreens` (moves your windows between virtual desktops; only the note and JSON are tested), `GiveFrameBack` (style bit restore), `SetEfficiency`/`FullSpeedBack`, `AresCommand` quoting, `WebRules.AppWindowArguments` with a backslash or odd address (`WebPageTests:139` checks one shape), or the `PlaceAll` retry count (13.7). `QuotaBarTests.cs:87-108` sets `STRUO_HOME`; no other test in the assembly reads it today (only `QuotaBarTests.cs:97` calls `AiQuotaBar.Read`), so the race is latent, not current. The test list was not fully re-audited.
- **Why:** the data-changing paths have no safety net.
- **Fix:** extract the frame-bit and fold decisions into pure functions and test them; add the `PlaceAll` retry test with the 13.7 fix; put the env-var test in a non-parallel collection when a second reader appears.
**Effort:** medium. **Recommendation:** Later (do the 13.7 test with that fix; the rest as time allows).
**Answer (the owner, 17 Dec 2026):** Later.

### 3613. Two tests that depend on the clock or the repo layout (15.13, 15.14)
- **What:** `UninstallerWaitTests.cs:14` starts `cmd /c start /b ping -n 5` and compares wall-clock time with 2.5 s (`:25, :29, :33`); CreateNoWindow is set. `CategoryDataTests.cs:15-20` walks up for `src/Roda.sln` and throws `InvalidOperationException` when it is missing; `:35` reads `docs/programs-categories/freedesktop-ddc.md`. Not run.
- **Why:** the timing tests can fail on a loaded PC (and the first always costs about 4 s); the DDC test fails in a copy without the solution above it.
- **Fix:** a shorter child with wider margins or an injected wait step (keep one real-process test); embed the DDC table as a test resource or skip when the doc is absent.
**Effort:** small. **Recommendation:** Later.
**Answer (the owner, 17 Dec 2026):** Later.

### 3614. Clock tests: keep two missing tests (16.16)
- **What:** `WheelPictureFiles` has no test, so the "file name only, cannot point outside the folder" rule (`WheelPictureFiles.cs:62`) is untested. `TaskStore` tests only assert `Problem` is null (`ClockTaskTests.cs:398, 410`). The file-watcher test (`:428-461`, exact count of 1) is weak as a flakiness case: its two writes (`:442-443`) are back to back.
- **Why:** the path-escape rule is the only security check in the clock/stamp part and has no test.
- **Fix:** add one test for a list entry like `..\evil.jpg` and one for `TaskStore.Problem` on an unwritable file. Leave `QuietMs` alone.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3615. Weak spots in the Ai, Clipboard and VirtualDesktops tests (17.14)
- **What:** `QuotaTests.cs:128-129` recompute the code's own formula; `:99-107` sets `STRUO_HOME` process-wide (restored in `finally`); no `[]` job test. `AllNineShippedProfilesLoad` (`AiTests.cs:36-42`) asserts the shipped ids; arguable. The gaps for 17.1 and 17.2 are confirmed. Other claims (fixed paths, no windows) were not re-checked.
- **Why:** a formula test that copies the code cannot fail when the formula is wrong.
- **Fix:** give the reset-time test a fixed expected value; add the `[]` job and unreadable-clipboard tests with the 17.1 and 17.2 fixes.
**Effort:** small. **Recommendation:** Later (add the two tests with their fixes).
**Answer (the owner, 17 Dec 2026):** Later.


## 9. Performance

### 3616. Idle and background work on feature screens (13.8)
- **What:** `Games.cs:484` `_edgeTimer` 250 ms with `Screens()` each tick (`:500`); it runs only while bars are aside or peeking (`:494-498` stops it otherwise), so it is not "the whole time a game is in front". design.md:352 limits timers "with no panel open"; this is a breach only while a game is full screen with bars aside. `SteamSignature` every 3 s on the UI thread, one `File.Exists` + write time per manifest (`:101-149`, `GamesTick` `:89`). `SteamLibrary.cs:359-395` `GameOf`/`Under` call `Normalise` (GetFullPath, `:170`) per game per call. `MediaSessions.cs:100` `_wake.WaitOne(1000)` poll loop (own thread), 3 s waits at `:193`. `ProgramFinder.cs:93-124` `StartMenuTargets` creates a COM shortcut per `.lnk` (called from `:43`). `GameLibraryWindow.cs:433-474` `DrawRow` rebuilds every tile per call (how often it is called was not checked). The safety-scan point does not hold with no feature screen (`FeatureDesktopHost.cs:812`). Not checked: `FactsOf` cost, `ReadSteam` parse size, whether the media API has events (the code uses raw COM vtable calls).
- **Why:** idle CPU and UI-thread hitches with a games room and a big library; a spun-down HDD can stall the UI thread in `SteamSignature`. Not measured.
- **Fix:** edge watch from a low-level mouse hook or a 1 s timer; precompute normalised library paths in `SteamLibrary.Read`; read Steam off the UI thread; replace the media poll with session events.
**Effort:** large. **Recommendation:** Later (measure first; the 250 ms timer is the one clear breach).
**Answer (the owner, 17 Dec 2026):** Later.

### 3617. TextsFile.Translate has no cache for texts without a translation (02.8)
- **What:** `TextsFile.cs:32-38` and `40-86`: no cache of hits or misses; the pattern loop (`55-68`) uses a 50 ms regex timeout (`163`). `AutoTranslate.cs:41-48` registers Loaded and SizeChanged for every FrameworkElement, but `OnLoaded`/`OnSized` return early when `Active` is false (`78, 93`), so English users pay nothing. Unmeasured.
- **Why:** a possible slow first layout of big menus in a non-English language.
- **Fix:** cache results (hit and miss) per language in a bounded dictionary. Measure first.
**Effort:** medium. **Recommendation:** Later (unmeasured, only non-English).
**Answer (the owner, 17 Dec 2026):** Later.

### 3618. Settings are saved with a full write and flush on every property change (03.13)
- **What:** `Settings.cs:64-74` saves per change; the `Settings` setter in `SettingsFile.cs:29-37` calls `SaveToFile` (`137-167`), `AtomicFile.cs:25-26` flushes; a second write at `SettingsFile.cs:156-165` for the stick copy. Not measured; the thread is whichever sets the property.
- **Why:** many small settings changes in a row cost a flush each, possibly on the UI thread.
- **Fix:** debounce the save (one timer of about 300 ms with a dirty flag) and flush on exit.
**Effort:** medium. **Recommendation:** Later (unmeasured; a debounce adds a lost-write window on a crash).
**Answer (the owner, 17 Dec 2026):** Later.

### 3619. Add and Remove of a Spoke part rebuild the whole list on every progress tick (05.14)
- **What:** `SettingsSpokesPanel.cs:279` the progress callback calls `showSpokeProgress`, which calls `showSpokes()` (`352-356`), which clears and rebuilds `_pnlSpokeRows` (`73-86`). The "click lands on a replaced control" part is weak (buttons are disabled while `_spokeBusy`).
- **Why:** wasted work and flicker while a part downloads.
- **Fix:** update only the one row's progress text.
**Effort:** medium. **Recommendation:** Later.
**Answer (the owner, 17 Dec 2026):** Later.

### 3620. Clock timers tick at 500, 200 and 100 ms (09.6, 11.7, 12.13)
- **What:** `Clock.xaml.cs:77` runs a 500 ms `DispatcherTimer` into `UpdateBar` and `UpdateBox` (85-90); `Clock.Box.cs:131-146` refills the box each tick when open, and a pinned box is always open; `FillBox` (148+) clears `_boxLines` and rebuilds. `ClockWindow.cs:61-64` runs a 200 ms `Refresh()`. `PanelWindow.Timers.cs:39` (100 ms, start/stop at 154-167) and `PanelWindow.Clock.cs:31` (200 ms, 117-131) run while the panel is shown. The part 10 nit about `NetworkMenu._ledTick` (every second for the life of the control) is in the tidy card.
- **Why:** design.md:352 says no timer at 500 ms or faster with no panel open. The clock exists only in safe mode and RodaPE (`MenuBarExtensionsShellExtension.cs:41-47, 65`) and two wake-ups a second is far under the budget of 80. The clock window and panel are visible, not idle (design.md:351-353), so no rule break there. Faces glide on their own 20-30 Hz timers (`ClockVisuals.cs:13-29`, `WatchFaces.cs:69-72`), so the 200 ms timer only refreshes text that changes once a second. A plain 1 s timer would drift against the second boundary and let digits lag by up to 1 s.
- **Fix:** Bar clock: tick on the second (or minute when no seconds shown) and update text in place. Clock window: 500 ms or align to the second boundary. Panel: start `_timersTick` only while `_tickers.Count > 0`; keep `_blockTick` at 1 s unless the big clock is showing.
**Effort:** medium. **Recommendation:** Later (small effect; the bar clock breaks a rule only in a minor surface).
**Answer (the owner, 17 Dec 2026):** Later.

### 3621. Logitech watcher can queue many full inventory sweeps and is never stopped (09.14)
- **What:** `LogitechDevices.cs:178` `_watcher.Changed += () => _ = RefreshAsync()` with no coalescing; `RefreshAsync` (184-197) is a full inventory under `_oneTalk`. `TalkAsync` (255-257) gives up after `TalkLimit` = 20 s (155), so the queue is bounded by time. No `Stop` on the singleton; `ScreenState` registers a power notification and never unregisters (289-296).
- **Why:** A burst of HID events (hub reconnect, receiver plug) runs sweeps back to back, and switching the item off leaves background work running.
- **Fix:** Drop a refresh if one is already waiting (a flag) and add a `Stop()` called when the item is removed.
**Effort:** small. **Recommendation:** Later (bounded by the 20 s limit).
**Answer (the owner, 17 Dec 2026):** Later.

### 3622. ClientPrograms.Locate walks Program Files while holding a lock, from the UI thread (14.12)
- **What:** `ClientPrograms.cs:111-120` holds `CacheLock` during `Search` (`:122-156`: registry, PATH, two directory levels of Program Files, Program Files (x86), LocalAppData\Programs). `MachinesPanel.Refresh` (`MachinesPanel.cs:368, 382`) calls `ClientPrograms.Several.Where(ClientPrograms.IsOnThisPc)`; Refresh runs from click handlers and `menu.Closed` (`:118, 138, 646`), so the UI thread. Cached 30 s, including a null result.
- **Why:** the first draw after each 30 s, per uncached program, can freeze the menu for as long as the disk walk takes.
- **Fix:** search outside the lock (lock only the dictionary) and compute the found set off the UI thread.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3623. Info stamp: COM and WMI work every 5 seconds, objects not disposed (16.4, 16.5)
- **What:** `InfoStampService.cs:407-422` `RefreshLoad` continues into `Render()`; `:472` calls `CurrentWallpaper()` every time, and `WheelWallpaperService.cs:237-253` creates a `DesktopWallpaperClass` per call. `PanelStateNow` (`:172-180`) reads the task through `TaskInfo.Read` on the UI thread (`:103, 119, 189`). `StampReader.cs:57-69` runs a WMI query every `ReadLoad` (5 s); `foreach (ManagementObject o ...)` does not dispose the objects at `:62, 177, 184, 221, 232, 237, 251` (the searchers are in `using`). `TempReader.cs` was not read.
- **Why:** a COM activation every 5 s forever and a UI-thread stall at start and when the stamp is switched on; undisposed WMI wrappers until the finalizer runs.
- **Fix:** call `CurrentWallpaper()` only when the spot setting is Auto and cache it; move the task-scheduler read to `Task.Run`; `using (o)` on each `ManagementObject`.
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3624. Clipboard history: cost grows with history size (17.11)
- **What:** `ClipboardHistoryStore.cs:427-431` `MatchesQuery` calls `GetFullText` (`:383-394`, `File.ReadAllText`) per text or file entry with a blob; `SaveLocked` rewrites the CSV on each capture (`:228, 595`) and sleeps inside the lock (`:609`); `CleanupOrphanBlobsLocked` runs on each `AddOrBump` (`:229`). Bounded by `MaxItems` (default 200, `ClipboardModels.cs:65`).
- **Why:** typing in the clipboard search reads many files per keystroke with many large entries; the lock is held while sleeping. Not measured.
- **Fix:** cache the text per entry for search; clean orphan blobs less often; do not sleep inside the lock.
**Effort:** medium. **Recommendation:** Later (bounded at 200 items).
**Answer (the owner, 17 Dec 2026):** Later.


## 10. Needs a run to settle

### 3625. Does clicking a card right after editing a field get swallowed on the change board? (04.4)
- **What:** `BoardWindow.xaml.cs:170-171` saves on `LostFocus`; `320-332` `WriteFields` always calls `Save()` and `Refresh()`; `266-285` clears and rebuilds the `ListBoxItem`s. The code is confirmed; the effect on the click rests on WPF's order (ListBoxItem takes focus, then notifies the list). Not run.
- **Why:** the first click on another card after typing may only commit the text and select nothing.
- **Fix:** `WriteFields` returns when no field differs from `_selected`; redraw only the card's own line, not `Refresh()`. Right either way.
- **Run that settles it:** in the board, type in Notes, click another card once, see if it is selected.
**Effort:** small. **Recommendation:** Yes (the fix is right either way).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3626. Does the Brightness flyout load its styles at all? (09.11)
- **What:** `BrightnessFlyout.cs:28` sets `Source = new Uri("RodaControls.xaml", UriKind.Relative)` in code, in a constructor that runs from the field initialiser `BrightnessMenu.cs:24`. The only `RodaControls.xaml` in the tree is in `Roda.MenuBarExtensions` (Glob); the other three uses are inside XAML (`BluetoothFlyout.xaml:11`, `MouseFlyout.xaml:8`, `NetworkMenu.xaml:14`), which resolve against the XAML file. No csproj links it into `Roda.exe`.
- **Why:** If it does not resolve, `new BrightnessFlyout()` throws in the `BrightnessMenu` field initialiser and the bar item for Brightness fails to build. Brightness is described as built (3137A), so it may work for a reason not seen (for example a dictionary merged by the app). Not run.
- **Fix:** Settle it with a run: start Roda with the Brightness item on and see whether `new BrightnessFlyout()` throws. If it does, use the pack URI `pack://application:,,,/Roda.MenuBarExtensions;component/RodaControls.xaml`.
**Effort:** small. **Recommendation:** Yes (run once; fix is one line).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3627. Does changing the Remote Desktop port take effect without restarting the service? (14.7)
- **What:** `RemoteDesktopSetup.cs:183-222` sets `PortNumber` (`:198`) and moves the firewall port (`:207-210`); there is no service restart, and no "restart" or "TermService" in `RemoteDesktopSetup.cs`, `MachinesRemoteDesktopWindow.cs` or the Machines tests. Whether Windows reads the new port without a restart is not in the code.
- **Why:** if a restart is needed, after Apply RDP still listens on the old port while the firewall allows only the new one, so inbound connections stop; Roda reads the registry back and shows the new port as "on, port N".
- **Fix:** the run that settles it: change the port on a test PC, then `Get-NetTCPConnection -State Listen -LocalPort <new>`. Do not add a restart before the run says it is needed (a restart drops sessions).
**Effort:** small. **Recommendation:** Yes (run it; it decides a medium bug).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Not built in batch 6b: the code sets the port and moves the firewall rule and never restarts TermService; whether Windows needs a restart cannot be settled from the code. Needs a run on a test PC.

### 3628. Does the control channel come back after Developer tools is switched off and on? (04.2)
- **What:** `ControlChannel.cs:140-145` `End()` disposes `_waiting`; `153-156` a synchronous pipe in `WaitForConnection`, `149` a loop on `_running`. Whether Dispose wakes the blocked call needs a run. The reviewer's result ("no working channel until restart") does not follow: `_running` is the same field the old thread reads again (`149, 158, 171`), so a thread that stays blocked serves the next client once the tick is back on. What follows is a second thread whose `new NamedPipeServerStream(..., 1, ...)` fails and logs a warning every 200 ms (`169-174`) while the old one holds the instance: log spam and a leaked thread.
- **Why:** log spam and a leaked thread after toggling Developer tools.
- **Fix:** async wait with a cancellation token that `End()` cancels (and `PipeOptions.Asynchronous`).
- **Run that settles it:** tick Developer channel off and on, run `Roda.exe /ctl status`, read the log.
**Effort:** medium. **Recommendation:** Later (low effect; confirm first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3629. Are text-box edits lost when the window closes before the box loses focus? (04.5, 06.7)
- **What:** (04.5) the change board has no `Closing`/`Closed` handler that saves (only `:60` `Closed` for `_open = null`; `BoardWindow.xaml:16` wires only `PreviewKeyDown`). (06.7) `SettingsWindowsToastsPanel.cs:49-56` saves the app lists only in `LostFocus`. Whether WPF raises `LostFocus` for the focused box when its window closes (Alt+F4, X, Esc) is not settled by the code.
- **Why:** if it does not, the typed note or "Leave out these apps" list is lost.
- **Fix:** save from `OnClosing` (board), and on `TextChanged` or `Closed` (toasts panel); cheap and safe either way.
- **Run that settles it:** type a note on the board, press Alt+F4, reopen; type "Slack, Teams" in "Leave out these apps", close Settings with X, reopen.
**Effort:** small. **Recommendation:** Yes (the fix is cheap and right either way).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Built in batch 6b (tests, hygiene, performance, checks), branch claude/review-b6b-tests.

### 3630. Does the first show of a watch face freeze the panel? (12.12)
- **What:** `WatchFaces.cs:335-337` `Get` bakes images under `lock (Made)` on the UI thread. About 1.25 million shading calls per picture, the reviewer's count; more for the Skeleton face.
- **Why:** A visible freeze when the user first picks a face or opens the panel with one chosen. No timing can come from reading.
- **Fix:** Settle it with a run: a stopwatch round the first `Classic()`/`Part()` call. If over about 100 ms, bake on a background task and show the face when ready.
**Effort:** small. **Recommendation:** Later (measure first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3631. Console game start: are launch errors swallowed? (13.9, error half)
- **What:** `FeatureDesktopHost.Consoles.cs:284` discards the task (`_ = PlayConsoleGame(owner, g);`); `PlayWithAres` (`:301-337`) has no try/catch around `AresLauncher.StartAsync`. Whether `StartAsync` throws or returns problems cannot be seen: `AresLauncher` is not in this worktree.
- **Why:** if it throws, a click on Play does nothing and tells nobody.
- **Fix:** the run that settles it: make `StartAsync` throw (point ares at a bad path) and click Play. If it throws, wrap in try/catch calling `TellNotStarted`.
**Effort:** small. **Recommendation:** Later (run first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3632. Does Wake-on-LAN leave the right network card on a PC with several adapters? (14.9)
- **What:** `WakeOnLan.cs:105-107` uses one `UdpClient` to `IPAddress.Broadcast` ports 9 and 7. That Windows sends the limited broadcast out of one adapter only is from the reviewer's knowledge, not seen in the code.
- **Why:** with a Tailscale or Hyper-V adapter the packet may leave through the wrong adapter, while Roda shows a success alert.
- **Fix:** the run: a PC with a Tailscale or Hyper-V adapter and a packet capture while waking a machine. If it fails: send once per up IPv4 interface to its directed broadcast, bound to that interface.
**Effort:** medium. **Recommendation:** Later (run first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3633. Is "Make this screen a room..." translated in the desktop right-click menu? (16.8)
- **What:** `Desktop.xaml.cs:709` sets `Label = "Make this screen a room..."` as a literal; other labels use `DisplayString`. `texts.json:3960` already has the entry with a Norwegian text. Whether the native shell menu path looks it up is not visible (the label goes into ManagedShell's menu builder).
- **Why:** if not, this entry stays English.
- **Fix:** the run: in Norwegian, right-click the desktop and read the entry. If English, use a `DisplayString` entry.
**Effort:** small. **Recommendation:** Later (run first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3634. Does the close-desktop question get translated? (17.12)
- **What:** `DesktopMenu.cs:348` shows the question through a `System.Windows.MessageBox` (native, no custom class found), which AutoTranslate's `FrameworkElement` hooks (`AutoTranslate.cs:41-48`) would not reach, so question and title probably stay English. (AutoTranslate does match `{0}` patterns, `:66-67`, so the placeholder worry is not the reason.) `texts.json:4036-4040` has the keys.
- **Why:** an untranslated question on a window-closing action.
- **Fix:** the run: in Norwegian, close a desktop that has windows and read the box. If English, use Roda's own message window.
**Effort:** small. **Recommendation:** Later (run first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3635. Installer icacls grant on an Entra-joined PC: does it resolve, and what if it fails? (18.2)
- **What:** `Installer/Roda.nsi:104-105, 111-112`: both `icacls` results go to `Pop $0` and nothing reads `$0` (confirmed). The grant uses `USERDOMAIN\USERNAME`. The failure story (no ACE for the user, so `File /r` fails) is not shown by the code: the `:104` grant includes CREATOR OWNER (`*S-1-3-0:(OI)(CI)(IO)F`) and `$INSTDIR` is created by this user at `:108`. If the `:111` icacls fails on the name, inheritance may not be removed at all. Whether Windows resolves `AzureAD\name` is not in the repo.
- **Why:** an unchecked failure gives a confusing install error (the `.onInstFailed` text at `:256` says "a file in use", always).
- **Fix:** the run: install with an Entra-joined sign-in and read `$0`. Fix either way: check `$0` and Abort with a clear message; granting by the user's SID (`System::Call`) is the stronger version.
**Effort:** medium. **Recommendation:** Later (run first; the Abort-on-error part is small and safe now).
**Answer (the owner, 17 Dec 2026):** Later.

### 3636. Does RodaPE carry Roda.Machines and QRCoder? List the publish folder (18.6)
- **What:** `Roda.Machines.csproj:6` says "Not used in RodaPE", but `Roda.MenuBar.csproj:18`, `Roda.MenuBarExtensions.csproj:38` and `Roda.Search.Shell.csproj:18` reference it unconditionally; `FeatureDesktops` is "Not in RodaPE" (`:5`) yet referenced unconditionally at `MenuBarExtensions.csproj:34`. The Machines uses in Search.Shell are behind a desktop-only branch (`SearchSession.cs:505-506`). The release script prints `Roda.Machines.dll=<present?>` for the PE folder (`roda-release-next/build-release.ps1:71`), so the author already watches for it. What lands in the folder was not published or listed.
- **Why:** if the DLLs ship, RodaPE gets QRCoder, ServiceController, System.Management and the phone jar, against card 400's size cut (19 MB).
- **Fix:** the run: publish RodaPE and list the folder. Then either condition the references (and the `#if !RODAPE` code) or fix the comments.
**Effort:** medium. **Recommendation:** Later (run first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3637. Does the piped install.sh get as far as installing? (18.17, run half)
- **What:** `install.sh:14` takes `HERE` from `BASH_SOURCE[0]`, and `:11` has `set -u`. Whether `BASH_SOURCE[0]` is empty when piped (`curl ... | bash`) and aborts the script first is not shown by the code.
- **Why:** if it aborts, the README one-liner never works; if not, the cwd file case in the security card applies.
- **Fix:** the run: `curl ... | bash` in WSL. Then fix with the `-f "${BASH_SOURCE[0]:-}"` check.
**Effort:** small. **Recommendation:** Later (run first).
**Answer (the owner, 17 Dec 2026):** Later.


## 11. Small tidy-ups

### 3638. Small tidy-ups in Roda.Common (part 01)
- `BarLayout.cs:5-6`: unused usings (`System.Collections.Generic`, `System.IO`) (not checked).
- `ClipboardWrite.cs:32-51`: nested try/catch for `Process.GetProcessById` and an outer catch-all in a diagnostic helper (not checked).
- `Dialogs.cs:7`: empty static constructor; line 17 bare `catch` turns any failure into the old dialog (not checked).
- `DayCycle.cs:105-118`: a custom picture path containing `;` is cut at the semicolon when read back from the setting (not checked).
- `HotKeyModifier.cs`: `NoRepeat` listed before `Shift` (value order) (not checked).
**Effort:** small. **Recommendation:** Later (nits; do when touching the file).
**Answer (the owner, 17 Dec 2026):** Later.

### 3639. Small tidy-ups in Localization, Logging and menus (part 02)
- `MenuBoxes.cs:504-530`: the `while (true)` body is not indented; the loop does end. Seen by the verifier.
- `MenuBoxes.cs:501`: magic `- 80` in the default room. Seen by the verifier.
- `TextsFile.cs:137`: `TranslateForTest` is production code used only by tests. Seen by the verifier.
- `Language.cs`: no space after the comma at 1082 and 1310; trailing spaces in some zh_TW/ko_KR/pt_BR values (35 entries, for example pt_BR:358, 366) (not checked).
- `MessageBoxButtonConverter.cs`: `ConvertBack` throws `NotImplementedException`; the "Yes" and "No" branches are identical (not checked).
**Effort:** small. **Recommendation:** Later (nits).
**Answer (the owner, 17 Dec 2026):** Later.

### 3640. Small tidy-ups in updates, stacks, dialogs and status icons (part 03)
- `RodaMessage.xaml.cs:92, 142`: `[STAThread]` on static methods does nothing (not checked).
- `ReleaseFetch.cs:104-111`: the `<summary>` of `DownloadCheckedAsync` sits above the `MaxSumsBytes` constant and `ReadTextBoundedAsync` (not checked).
- `WindowsMode.cs:9-19`: two `<summary>` blocks stacked on `LightDarkSwitch` (not checked).
- `StatusIcons.cs`: the `BarSize` comment says the icon is "a step larger" but the constant is 24 "one to one" (not checked).
- The 380 DIP column width is written three times (`PanelColumn.WidthDip`, `StatusColumn.PanelWidth`, `StatusColumn.HeadWidth`, and `PanelWindow.PanelWidthDip`); share one constant (not checked).
**Effort:** small. **Recommendation:** Later (nits).
**Answer (the owner, 17 Dec 2026):** Later.

### 3641. Small tidy-ups in the control channel, commands and board (part 04)
- `ControlChannel.cs:39` lists ten commands (status, quit, restart, windows, panel, alert, picture, log, setting, ai), not nine, while `ControlCommands.Names` (`ControlCommands.cs:22`) has 22: two lists to keep in step; print `Names`. Checked.
- `ControlCommands.cs:45` compares `errors == "true"` case-sensitively, so `errors=True` is silently false. Seen by the verifier.
- `ControlCommands.cs:476-501` and `555-562` write a PNG per call into `%TEMP%\Roda\pictures` (`494, 555`) that nothing deletes. Seen by the verifier.
- `OpenLocationCommand.cs:69-72` `catch { return false; }` swallows the error with no log line. Seen by the verifier.
- `BoardWindow.xaml.cs:222, 399` `SaveFileDialog` / `OpenFileDialog` are shown without an owner window (not checked).
**Effort:** small. **Recommendation:** Later (nits).
**Answer (the owner, 17 Dec 2026):** Later.

### 3642. Small tidy-ups in Settings and helpers (part 05)
- `SettingsUI.xaml.cs:95` `Step("statuspanel",loadStatusPanelTab)` lacks a space. Confirmed.
- `SettingsClipboardPanel.cs:41-42, 62-68`: a saved value not in the combo's list (for example `ClipboardMaxItems = 300`) shows as 200 / 30 days while the setting keeps its real value; `maxIdx >= 0 ? maxIdx : 1`. Confirmed.
- `SettingsUI.xaml.cs:~617` `icon_PreviewMouseMove` has `try { DragDrop.DoDragDrop(...) } catch { }`; tray icons can only be pinned by dragging (no keyboard route). Confirmed.
- `SendToAi.cs:57` uses `Dispatcher.CurrentDispatcher` inside the hook lambda; capture it once at `Start`. Only `SendToAi.Start` is called (`Program.cs:333`); `Stop()` (line 66) has no caller. Confirmed.
- `CursorPicker.cs:~98-102, 91`: a new `Cursor` (native handle) and 15 images on every `Refresh`, never disposed. Confirmed.
**Effort:** small. **Recommendation:** Later (nits; the CursorPicker handle leak first).
**Answer (the owner, 17 Dec 2026):** Later.

### 3643. Small tidy-ups in themes, restart and start-up (part 06)
- `Glass.xaml:7`, `Metal Dark.xaml:6` (and `Metal Light.xaml:6`): the comment "every key Light.xaml sets is set here too" is untrue (`DisabledColor` is only in `Light.xaml:104`; `Dark.xaml` has none). Confirmed; fix the comment or drop it.
- `ShellRelaunch.cs:93` and `Watchdog.cs:143`: `Process.GetCurrentProcess()` and the `Process.Start(...)` result are not disposed. Confirmed.
- `SignInStart.cs:147-154`: waits up to 90 s polling every 50 ms with `Thread.Sleep`; 250 ms would do (a start-up wait, not an idle timer, so only a note). Confirmed.
- `SettingsUpdatesPanel.cs:63, 81`: literal `Color.FromArgb(40,128,128,128)` and `Padding(10,2,10,2)` on every button instead of a theme key and the shared style. Confirmed.
- `SomeWindow.xaml.cs:143`: a string join of translated words (covered by the "words built with +" card).
**Effort:** small. **Recommendation:** Later (nits).
**Answer (the owner, 17 Dec 2026):** Later.

### 3644. Small tidy-ups in Roda.MenuBar, part 1 (07 nits)
- `MenuBar.Desktops.cs:24-25` says the desktop button is "at the end of the left side"; it has been in the middle since 2610C. (not checked)
- `MenuBar.Centre.cs:50-51` has two blank lines. (not checked)
- `FrontProgramMenu.cs:34` and `:176` `_target` is assigned and only read to set `h`; a local does the same. (not checked)
- `MachinesQemuDialogs.cs:169, 176` buttons named "..." and "x" have no `AutomationProperties.Name` (a dialog, not a bar). (not checked)
- `MachinesPanel.cs:372` `_managerPresent ??=` caches `File.Exists(HyperV.ManagerPath)` for the whole session, so Hyper-V Manager appearing later is missed until restart. (not checked)
- Seen outside the part: `RemoteDisconnectButton` is a local in `MenuBar.Desktops.cs:34-36`; whether `closeDesktopMenu` needs a Detach was not checked. `FlatMenuButton.cs:77` `CornerRadius(4)` literal (design says a 4 px cut, fine, but not read from a key). (not checked)
**Effort:** small. **Recommendation:** Yes (all small and mechanical).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6c (small tidy-ups), branch claude/review-b6c-tidy: the nits that still held and had a clean fix. Skipped nits (decision needed, bigger than a nit, or no longer true) are listed in the batch 6c PR.

### 3645. Small tidy-ups in Roda.MenuBar, part 2 (08 nits and hot keys)
- `ProgramsMenu.xaml.cs:987-1013` `IconPaths` repeats the same path data three times; share the constants. (checked, confirmed)
- `MenuBar.xaml.cs:350` `target.Contains("://") || target.Contains(":")`: the second already covers the first. (checked, confirmed)
- `MenuBarHotKeyService.cs:42-57` calls `unregisterRodaMenuHotKey` synchronously while the register is dispatched (88, 103); `HotKey.cs:70, 88` use `IntPtr.Zero` (thread-bound). The setters found are all on the UI thread (`SettingsUI.xaml.cs:1034`, `SettingsMenuBarPanels.cs:270`), so no failing path today (08.9). Fix if wanted: dispatch the unregister too. (checked, latent)
- `MenuBar.xaml.cs:841-848` lists settings that `MenuBarItemSwitches.RebuildOn` (`MenuBarItemSwitches.cs:180-190`) also lists; one list would do. (not checked)
- Catch-alls the caller cannot trigger: `ProgramsMenu.xaml.cs:1054-1057, 1072-1075, 736, 471-472`, `StacksContainer.xaml.cs:189`. (not checked)
- `ProgramsMenu.xaml.cs:965-968` four helpers each re-read the store through `Chosen`, and `Chosen.Value` throws if the colour is cleared between reads; read once per section. (not checked)
- Seen outside the part: `PartState.cs:287-291` recursive delete (see 08.5); `RemoteDisconnectButton.cs:30` ends the remote session on one click (tooltip says so; asked for on 15 Dec; for the record only). (not checked)
**Effort:** small. **Recommendation:** Yes (small cleanups; the first two are confirmed).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6c (small tidy-ups), branch claude/review-b6c-tidy: the nits that still held and had a clean fix. Skipped nits (decision needed, bigger than a nit, or no longer true) are listed in the batch 6c PR. Left: decision 3818 (Chosen read once).

### 3646. Small tidy-ups in Roda.MenuBarExtensions, part 1 (09 nits)
- `ForegroundWindowTracker.cs` (`Clipboard/ForegroundWindowTracker.cs:18`) `Process.GetCurrentProcess().Id` leaks the Process object; use `Environment.ProcessId`. (checked, confirmed; also in 07.17)
- `BatteryItem.cs:63-69, 92-97` catch-all `catch` around `SystemInformation.PowerStatus`. (not checked)
- `ClipboardPopupWindow.xaml`: every row's Paste/Copy/Pin/Delete buttons carry the same `AutomationProperties.Name` ("Paste item"), so a reader cannot tell rows apart. (not checked)
- `ClockConverterWindow.Open`: `Activate()` does not restore a minimised window (ResizeMode.CanMinimize). (not checked)
- "Roda addition (date, card)" provenance comments in headers restate history (`BatteryRing.cs`, `BrightnessFlyout.cs`). (not checked)
- Seen outside the part: `AccessibleNames.cs:30-31` only names `ButtonBase` and `MenuItem` (covered in 09.8/10.5). The clipboard history is stored on disk (`RodaFolder.Clipboard`); whether it is encrypted was not checked, which matters for 09.1. (not checked)
**Effort:** small. **Recommendation:** Yes (small; the same-name buttons are worth doing for Narrator).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6c (small tidy-ups), branch claude/review-b6c-tidy: the nits that still held and had a clean fix. Skipped nits (decision needed, bigger than a nit, or no longer true) are listed in the batch 6c PR. Left: decision 3816 and 3818. Built as 3823A (PR 414): BatteryItem.HasBattery returns false when the read fails.

### 3647. Small tidy-ups in Roda.MenuBarExtensions, part 2 (10 nits)
- Dead state: `VolumeMenuBarExtension._volume` (`VolumeMenuBarExtension.cs:12, 30`) is assigned and never read; `SystemTrayMenuBarExtension._systemTrays` (14, 34, 41-45) is only added to and removed. (checked, confirmed)
- Dead branch: `WifiNetwork.Name` has a "(hidden network)" case (`NetworkService.cs:81`), but `GetNetworks` drops every row with an empty SSID (784). (checked, consistent with the claim)
- In rail mode `SystemTray.xaml.cs:44` replaces `Content`, so `PinnedItems`, `UnpinnedItems`, `PromotedItems` and `btnToggle` leave the tree, but the constructor still wires them (49-54). (not checked)
- `catch { }` with no log at `NetworkService.cs:259-260, 561, 1090, 1146` and `Debug.WriteLine` at `VolumeFlyout.cs:33, 107, 367, 438`; ShellLogger would show them in release. (not checked)
- `NetworkMenu._ledTick` (`NetworkMenu.xaml.cs:52`) fires every second for the life of the control; allowed (1 s) but could start when the Ethernet icon appears. (not checked)
- Seen outside the part: `VolumeFlyout.cs:179-187` has its own reopen guard (`_closedAt`), and `FeatureDesktops/JobsButton.cs:72-79` another (250 ms), while the shared one is 3153A. `AirplaneMode.IsOn()`/`Set()` run on the UI thread at `NetworkMenu.xaml.cs:384, 391`; whether they block was not read. (not checked)
**Effort:** small. **Recommendation:** Yes (small; the dead fields are confirmed).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6c (small tidy-ups), branch claude/review-b6c-tidy: the nits that still held and had a clean fix. Skipped nits (decision needed, bigger than a nit, or no longer true) are listed in the batch 6c PR. Leftovers PR #407: five silent catches log in NetworkService.cs; decisions 3817 and 3818.

### 3648. Small tidy-ups in the status panel, part 1 (11 nits)
- `ErrorReport.cs:168` `HideAccount` turns the profile folder `bob2\x` into `~2\x` when the account's folder is `bob` (prefix match without a separator). Match the folder followed by `\`, `/` or the end. (checked, confirmed)
- `AppBarLines.cs:108` `Normalise`: a bare `catch { }`; narrow it to `ArgumentException`/`NotSupportedException`/`PathTooLongException`. (checked, confirmed)
- `AppBarPanel.xaml.cs:240` plain `Border` with `CornerRadius(5)`, `AppBarPanel.Phone.cs:302` `CornerRadius(14)`, `ClockVisuals.cs:415` `RadiusX = 6`: round corners where the design says corners are cut; `DecoBorder` is used elsewhere in the same files. (not checked)
- `ActionCentreHost.cs:405` `OnToast` catches every exception from `new ToastWindow(alert).ShowToast()` into `Debug.WriteLine`; an urgent alert fails with no trace. Log with `ShellLogger`. (not checked)
- Formatting slips: `ActionCentreHost.cs:235` `=>_edges`, `AlertItem.cs:43` `Red =Frozen`, `BigClockView.cs:183` `pick,IsChecked`. (not checked)
- Seen outside the part: `StartupWatcher.cs:107-115` `ReadLive` is called on the fast pool task in `AlertSources.CheckFast` with no guard; a throw would also drop the disk and CPU results of that round. `StartupWatcher.cs:144-163` `ReadFolder` ends with a bare `catch { }`. `IActionCentreOptions.cs:51` `bool TimeSyncCheck => false;` has no change event (why 11.1 needs more than a one-line fix). (not checked)
**Effort:** small. **Recommendation:** Yes (the first two are confirmed bugs on a small scale).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6c (small tidy-ups), branch claude/review-b6c-tidy: the nits that still held and had a clean fix. Skipped nits (decision needed, bigger than a nit, or no longer true) are listed in the batch 6c PR. Left: decision 3818 (corner radii). Built as 3819A (PR 414): placeholder square and today marker use cut corners; not looked at on screen.

### 3649. Small tidy-ups in the status panel, part 2 (12 nits)
- `IActionCentreOptions.cs:35-36` says "On by default" for `MirrorWindowsToasts`, but the member returns `false` (`Settings.cs:644` default is true). (checked, confirmed)
- `PanelWindow.xaml.cs:63` `_center.Changed += ...` is never removed in `Closed` (88-93 removes only `onCenterChanged`), and `_blockTick` is not stopped there (`Clock.cs:131` stops it only on hide). (checked, confirmed)
- `PanelWindow.ClockMenu.cs:9` `using System.Windows.Documents;` looks unused. (not checked)
- `ThemeChoiceMenu.cs:22-26` repeats each theme's colours as hex literals and shows the checked theme with a typed check mark instead of `MenuItem.IsChecked` (a screen reader cannot read the state). (not checked)
- `ScreenMonitors.cs:93-127` three WMI searcher blocks for the same class pair; one helper would do. (not checked)
- Seen outside the part (not checked): `src/Roda/StartupWindow.xaml.cs:171` `AskAndRunAsAdministrator` calls `StartupAdminLauncher.Run(job)` on the UI thread although its doc says "Blocks: call it off the UI thread" (the window freezes during the UAC prompt); `:174` `_log.Items.First(...)` throws if the entry is gone; `StartupAdminLauncher.cs:60` catches only `IOException` when deleting the job folder.
**Effort:** small. **Recommendation:** Yes (small; the StartupWindow UI-thread block is worth a look with 06.1).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6c (small tidy-ups), branch claude/review-b6c-tidy: the nits that still held and had a clean fix. Skipped nits (decision needed, bigger than a nit, or no longer true) are listed in the batch 6c PR. Leftovers PR #407: unused using removed, StartupAdminLauncher tolerates UnauthorizedAccessException; decision 3818 (ThemeChoiceMenu).

### 3650. Small tidy-ups in Roda.FeatureDesktops (part 13)
- `WinApi.cs:178`: four `if` statements on one line (checked).
- `WebPageWindow.cs:466`: `Thread.Sleep(60)` up to five times on the UI thread in the clipboard retry (checked).
- `FeatureBar.cs:197-198`, `JobsButton.cs:28-35`: `Frozen` brush helpers repeated (see the dead-code card) (not checked).
- `ProgramFinder.cs:178, 180`: `Process` objects from `Process.Start` not disposed; `Games.cs:220` uses `?.Dispose()` (not checked).
- `FeaturePoster.cs:28`: static mutable `Width` used while drawing; single-threaded today (not checked).
**Effort:** small. **Recommendation:** Yes (batch with the dead-code card).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6c (small tidy-ups), branch claude/review-b6c-tidy: the nits that still held and had a clean fix. Skipped nits (decision needed, bigger than a nit, or no longer true) are listed in the batch 6c PR.

### 3651. Small tidy-ups in Roda.Machines (part 14)
All five were not opened by the verifier.
- `Launchers.cs:52, 54`: a title ending in a backslash breaks the quoted `--title "..."` (QuoteArg is used for the program but not the title) (not checked).
- `AndroidShortcuts.cs:31-41`: `FileNameFor` does not handle Windows reserved names (an app named "CON" gives an invalid .lnk name); `RemoteParse.RdpFileName` does (`Parsing.cs:381-402`) (not checked).
- `AndroidShortcuts.cs:86`: one `COMException` from a damaged .lnk stops the rebase of all later shortcuts (not checked).
- `PhoneIcons.cs:318`: `PhoneIconStore.Keep` rewrites the whole `icons.txt` for every app, quadratic with hundreds of apps (not checked).
- `RemoteDesktopSetup.cs:109`: `ValidAccount` ends in `$`, which in .NET also matches before a trailing newline (harmless inside the single-quoted PowerShell string) (not checked).
- Tests: the "good injection test at MachinesTests.cs:797" and the ACL test (`:378-402`, restores the ACL in `finally`, but a crash between `SetAccessControl` and the try leaves an undeletable folder in %TEMP%) were not opened by the verifier (not checked).
**Effort:** small. **Recommendation:** Later (all minor and unchecked).
**Answer (the owner, 17 Dec 2026):** Later.

### 3652. Small tidy-ups in AppGrabber, window bar, Programs, Places, Board and Infrastructure (part 15)
- `ApplicationInfo.cs:481-520`: `Equals` returns true for equal Path whatever the Name, while `GetHashCode` is `Name ^ Path`, so a renamed copy has an equal Path and a different hash; latent, no HashSet or Dictionary keyed on it was found (checked).
- `AppGrabberService.cs:519, 723, 768, 884`, `ApplicationInfo.cs:437`, `CategoryList.cs:317`: `EndsWith(".lnk")` is the culture-sensitive overload (checked).
- `AppGrabberTaskCategoryProvider.cs:202`: `categoryChangeDelegate()` has no null check, while `:87, :97` use `?.` (checked).
- Stale `%LOCALAPPDATA%\Roda` comments in `LaunchCounts.cs:3`, `ProgramFilter.cs:6`, `ProgramSorter.cs:11, 36`, `TopPrograms.cs:5` (checked).
- `RodaBackgroundService` calls `ServiceStartTask.Start()` at `:15` with no null check (checked).
- Not checked: `Category.Remove`/"All" claim and its `catch { return false; }`; the `PathToApp` COM release on the failure path; `Process.Start` null with `UseShellExecute`; `ProgramUpdatesWindow` (`ConfirmAsync` does not set `_busy`, `_open.Activate()` does not restore a minimised window, async void lambdas); `WindowsPins.Read` fields written on a background STA thread without volatile or lock; the cross-thread `window.Category` set from `Task.Run` (`:185`).
- Not checked: defensive code with no failing path (`WindowInterop.IsCloaked` try/catch, `FindTaskbarWindows` empty catch, `TitleBarPins.GuessButtonWidth`, `CommandService.Start` try/catch, `ProgramFacts.SafeFileName/Expand`, `ProgramClassifier.SafeExtension`); `WindowManager` timer stopped at `:89` but Dispose not read; `ExtensionService.Stop` on extensions whose Start failed; `AddManagedShellLogging` null `configure`; `RodaBar(bool liveSweep)` preview constructor and `_hiddenOnScreen` never cleaned; TitleBarPin and Programs windows caret button with only a ToolTip, `Brushes.SeaGreen/IndianRed`.
- Not checked: `IApplicationUpdateService` has one do-nothing implementation (`NoUpdateService`) yet is injected into MenuBar, MenuBarWindowService, SettingsUI and SettingsUIService (plausible, not opened).
- The five reviewer nits (BoardCsv has no formula-injection guard; `excludedNames` substring match; TitleBarPins hooks 0x8001-0x800B per process; `NoUpdateService` empty bodies; `EditModeTests.Dispose` empty catch) were not checked individually.
**Effort:** small. **Recommendation:** Later (most are unchecked; take the checked ones with the next edit of those files).
**Answer (the owner, 17 Dec 2026):** Later.

### 3653. Small tidy-ups in Clock, DynamicDesktop and InfoStamp (part 16)
The verifier did not re-read any of the five nits.
- `ToggleDesktopOverlayCommand.cs:28-29, 47-48`: `_desktopManager` is dereferenced before the `!= null` checks that follow (not checked).
- `DesktopManager.cs:383` `ShellWindow?.Dispose()` after a null check; `Desktop.xaml.cs:834` `_fileWorker != null` can never be false; `DesktopIcons.xaml.cs:169-173` the second error box is unreachable (not checked).
- `WheelWallpaperService.cs:120-126`: in the "Roda draws itself" branch `TurnOff` returns without clearing `_pickedElsewhere`; harmless now (not checked).
- `InfoStampService.cs:186`: `Process.GetCurrentProcess()` never disposed, once (not checked).
- `InfoStampView.cs:63-65`: brushes created in every `Show` (each 5 s) are not frozen (not checked).
**Effort:** small. **Recommendation:** Later.
**Answer (the owner, 17 Dec 2026):** Later.

### 3654. Small tidy-ups in Search.Shell, Ai, Clipboard and VirtualDesktops (part 17)
- `HookConnector.cs:173-186` `JsonChange`: `RemoveOurs` then `Merge` re-appends Roda's entry at the end and `DeepEquals` is order-sensitive. The status does not use it (`SettingsAiPanel.cs:131` uses `StateOf`, which ignores order) and Connect is disabled when Connected (`:136`), so the reviewer's "status shows needs change" does not hold. A reorder is reachable only in the Partly state or through `/ctl` (`ControlCommands.cs:183`). At most a note (checked).
- Duplicate default exclusion list: `ClipboardModels.cs:69-75` and `Settings.Clipboard.cs:51`; `DefaultExcludedApps` is used only at `ClipboardModels.cs:69, 81`. Share one list (checked).
- "Go to" text duplicated: `DesktopMenu.cs:272` `$"Go to {d.DisplayName}"` vs `DesktopButtonLogic.cs:83` `DotTip`; reuse `DotTip` (checked).
- `DesktopService.cs:414`, `Backends.cs:216`: `Process.GetCurrentProcess()` not disposed; `Environment.ProcessId` does the job (not checked).
- `SegmentDisplay.OnRender` clones a brush on every render (not checked).
- `CentreSearchWindow.xaml:102` literal `#55000000` dim colour; a window dim, so only a nit (not checked).
- `InternalBackend` never releases its COM objects explicitly; layout validated only through the constructor check (not checked).
- `DesktopLogic.cs:99-101` comment names "this laptop is 26200", a machine detail in a code comment (not checked).
**Effort:** small. **Recommendation:** Yes (the three checked ones are one-liners).
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6c (small tidy-ups), branch claude/review-b6c-tidy: the nits that still held and had a clean fix. Skipped nits (decision needed, bigger than a nit, or no longer true) are listed in the batch 6c PR.

### 3655. Small tidy-ups in build, installer, hooks and scripts (part 18)
- `dev/Roda.Mcp/RodaTools.cs:163-164`: `ExePath(string platform)` ignores its parameter, so "rodape" builds the PE into the same Debug exe the next `roda_start` launches (checked).
- `dev/Roda.Mcp/Roda.Mcp.csproj:12`: `<UseWindowsForms>false</UseWindowsForms>` is the default; harmless (checked).
- `art/Make-Wallpapers.py:1` says "for the installer"; lines 5-6 were not checked; since 2672C the pictures are a separate part (`Roda.csproj:116-120`) (checked for line 1).
- `Installer/Roda.nsi:256`: the `.onInstFailed` message always says "a file ... in use" (checked).
- Dated "Roda change (date, card)" history comments in many csproj files (`Roda.csproj:4, 8, 26, 28` and more) restate what the file shows (checked). Mixed tabs and spaces in `Roda.Common.csproj` and `Roda.AppGrabber.csproj` (not checked).
- CLAUDE.md contains mojibake ("45Â°" in the paragraph on corners): an encoding error (seen outside the part, not checked by the verifier).
**Effort:** small. **Recommendation:** Yes.
**Answer (the owner, 17 Dec 2026):** Yes.
**Status:** Partly built in batch 6b, branch claude/review-b6b-tests: UseWindowsForms line, Make-Wallpapers.py wording, .onInstFailed text and three Roda.csproj history comments. Not done: other csproj comments, mixed tabs and spaces (not checked). Leftovers PR #407: csproj history comments and tabs; decision 3813 (the dated Roda addition comments).


## 12. Considered and not proposed

The verifiers showed these findings do not hold. Each is listed so nothing is dropped.

- **03.15** `WindowsSettingsPages` shared tree is mutated at run time without a lock: does not hold. The shared tree is changed only in `WindowsSettingsPages.Fill`, called at `SettingsMenu.cs:234-237` inside `dispatcher.BeginInvoke` (the reader thread builds its own lists, `:232-233`), so on the UI thread; searches run on the UI thread too (`SearchSession.cs:132`, `SettingsMenu.cs:515`). The finding's premise (another thread enumerates while `Fill` runs) is not in the code.
- **08.6** Incoming-connections window can stay stuck on "Reading...": does not hold. Both callees swallow their own failures: `IncomingSessions.cs:139-175` (`ReadActive` try/catch), 399-418 (`CaptureWevtutil` catch returns ""), 278-353 (`ParseEventLogXml` try/catch). No throwing path found (`RemoteExtrasDialogs.cs:488-506`).
- **11.12** Test gaps in the status panel: mostly wrong. The reviewer looked only in Roda.ActionCentre.Tests. `TimeSyncStatus.Parse`, Suspect, AlertMessage and OffsetSentence are tested in `Roda.Clock.Tests/ClockLogicTests.cs:512-533`; the timer `StateLines`/`LoadState` round trip at `ClockLogicTests.cs:362-377`; `LevelTracker` at `AlertRulesTests.cs:99`. Only the glue in `CheckTimeSyncCore` and the `SetTimeNowAsync` outcomes are untested; that remainder is noted in the clipboard/clock tests card (09.20).
- **17.6** Hook Connect rewrites a connected file when Roda's entry is not last: the status does not use `JsonChange`; `SettingsAiPanel.cs:131` uses `StateOf` -> `JsonState`/`CountJson` (`HookConnector.cs:129-160`), which ignores order, so it shows Connected, and the Connect button is disabled when Connected (`SettingsAiPanel.cs:136`). Only a note remains (see tidy card for part 17).
- **15.15 (part)** `ListExtensions.AddRange(params)` unused: it is used with several arguments at `MenuBarExtensionsShellExtension.cs:44, 56, 75`; `IRodaShellItemCommandInfo` also has consumers (`FilesMenu.cs:471`, `StacksScroller.xaml.cs:187-194`, `DesktopIcons.xaml.cs:203-210`).
- **15.12 (part)** `ListExtensions.AddRange` unused: same as above, it is used.
- **15.6 (part b)** window bar buttons `btnDesktop`, `btnList`, `btnSwitch` have no names: each has a ToolTip (`RodaBar.xaml:422-423, 429-430, 439-440`) and a TextBlock label, and `BarTextsTests.cs:94, 119-137` accepts a tooltip as the name.
- **13.2 (part)** Jobs button has no `AutomationProperties.Name`: `AccessibleNames` (`Roda.Common/Localization/AccessibleNames.cs:28`) names a ButtonBase from its own content text.
- **13.3 (part)** "no names for screen readers" and "four flat styles": `AccessibleNames.Apply` (`AccessibleNames.cs:47-67`) names every ButtonBase from its tooltip; there are three flat templates, not four.
- **13.4 (part)** "no keyboard path" for the library tiles: `ConsoleLibraryView.cs:430-456` `OnKey` moves the selection and Enter plays; `GameLibraryWindow` is `Focusable = true` (`:141`).
- **14.8 (part)** `NewMachine.cs:54-57` unbounded wait: that is `qemu-img convert` of a whole disk, where the unbounded `WaitForExit()` is deliberate and `ReadToEnd` drains the progress output.
- **14.11 (part)** Docker Desktop starting and answering with an error body: `Get` (`Containers.cs:284-288`) uses `GetStringAsync`, which throws `HttpRequestException` on a non-success status and is turned into null, so it never reaches the parser.
- **15.2 (part)** same-drive `Directory.Move` fails on unreadable children: it is a rename (`RodaFolderMove.cs:181`) and nothing there needs read rights on the children.
- **16.12 (part c)** Ctrl+V and the menu Paste behave differently on a cut: not shown; the menu path (`Desktop.xaml.cs:741`) is ManagedShell code outside the worktree.
- **17.13 (part)** bare catches in `SearchSession.cs:192, 319, 744` and `DesktopService.cs:159, 318, 335, 348, 408, 448` as "cannot happen": they wrap COM, registry or window calls that can fail; `ISearchToggle` is used as the cross-assembly type test at `ToggleSearchCommand.cs:69`.
- **16.16 (part)** widen `QuietMs` to 300: the two writes (`ClockTaskTests.cs:442-443`) are back to back, so the flakiness case is weak.
