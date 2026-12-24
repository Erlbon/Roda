# Spoke-Ego Handover

**Date:** 20 Dec 2026  
**Status:** v1 built, wired, and published (`Erlbon/Spoke-Ego` `v0.1.0`); not yet run live on a Windows desktop  
**Decisions:** `docs/ROADMAP.md` §3z (`3850A–3858A`, `3860A–3865A`), `docs/action-centre-handover.md`  
**Spoke repository:** `https://github.com/Erlbon/Spoke-Ego` (Apache-2.0, release `v0.1.0` with `Spoke-Ego-0.1.0-win-x64.zip` + `SHA256SUMS`)

---

## 1. What Is Built

### A. `Erlbon/Spoke-Ego` (`v0.1.0`, commit `6d91f1d`)
- **Encrypted local vault (`src/Ego.Core/VaultStore.cs`):** Per-secret AES-256-GCM with unique random 256-bit DEKs and 96-bit nonces, AAD binding `vault_version | secret_id | namespace | key_version`, master key wrapped with Windows DPAPI (`DataProtectionScope.CurrentUser`, `3851A`), metadata stored outside ciphertext, atomic temp-file writes, and `CryptographicOperations.ZeroMemory` on plaintext buffers.
- **Grants, replay guard & audit chain (`src/Ego.Core/GrantStore.cs`, `ReplayGuard.cs`, `AuditLog.cs`, `EgoService.cs`):**
  - Policies: `Silent`, `AskOnce`, `AskEveryTime`, `WindowsHello`, `Deny`.
  - Per-request 128-bit nonce + ±30s UTC timestamp replay protection.
  - SHA-256 hash-chained JSONL audit log (`audit.tail`, `audit.verify`; never logs secret values).
  - Atomic batch migration RPC (`secret.migrate_batch`) with read-back verification and `Silent` auto-grant for the owning Spoke (`3855A`, `3858A`).
- **Named-pipe daemon (`src/Ego.Daemon/`):**
  - Pipe `\\.\pipe\Roda.Ego.<UserSID>`, local-only, user-SID DACL, JSON-RPC 2.0 (`HeaderDelimitedMessageHandler`).
  - **Caller verification (`TrustedCallerManifest.cs`, `3852A`):** Resolves client PID → full exe path → SHA-256 against `%LocalAppData%\Roda\Spoke-Ego\callers.json`. Automatically reloads `callers.json` when its `LastWriteTimeUtc` changes (no daemon restart required when Spokes update).
  - **Live approval prompt (`EgoPipeServer.cs`, `Program.cs`, `3858A`, `3862A`):** `EgoPipeServer` implements `IApprovalPrompter`, routing `approval.prompt` JSON-RPC requests to the connected `roda-shell` client (60s timeout → `EGO_PROMPT_TIMEOUT`, fails closed to `Deny` if `roda-shell` is disconnected).
  - **Windows Hello (`WindowsHelloConsentVerifier.cs`):** Uses `UserConsentVerifier` per grant.
  - **Live notifications:** Pushes `grant.revoked` and `secret.changed` to connected clients.
- **Docs & packaging:** `docs/THREAT-MODEL.md`, `docs/INTERFACE.md`, `pack.ps1` (runs Release tests, publishes win-x64 `ego-daemon.exe`, creates zip + `SHA256SUMS`).

### B. `Erlbon/Roda` (desktop build only; excluded from RodaPE via `#if !RODAPE`)
- **Spoke Manager entry (`src/Roda.Common/Spokes/spokes.json`):** Part id `ego` (`Erlbon/Spoke-Ego`, `Spoke-Ego-*-win-x64.zip`, `programs:Spoke-Ego`, `ego-daemon.exe`, Apache-2.0).
- **Caller manifest writer (`src/Roda.Common/Ego/EgoCallerManifest.cs`):** Atomically hashes `Roda.exe` (`roda-shell`) and installed Spoke executables (`spoke-garrio`, `spoke-quaero`, `spoke-quadrum`, `spoke-generalmajor`) and writes `%LocalAppData%\Roda\Spoke-Ego\callers.json`.
- **Zero-dependency pipe client & store (`src/Roda.Common/Ego/EgoPipeClient.cs`, `EgoSecretStore.cs`, `EgoMigrator.cs`, `EgoUiModel.cs`):**
  - Handles outgoing RPC calls, incoming `grant.revoked` / `secret.changed` notifications, and server-initiated `approval.prompt` requests.
  - `EgoSecretStore` falls back cleanly to Windows Credential Manager when `ego-daemon.exe` is not running (never bypassing an explicit `Deny` or failed Windows Hello).
  - The names of what Ego holds for Garrio (never the secrets) are noted in Credential Manager under `Roda/Garrio-in-ego/`, so a history key that was moved does not look missing while Ego is not running: a new key made then would replace the real one (24 Dec 2026). A move that did not finish is tried again while connected.
  - `GarrioSecrets.DefaultStore` (`src/Roda.Common/Garrio/GarrioSecrets.cs`) routes parameterless `new GarrioSecrets()` calls through `EgoSecretStore` while keeping custom-prefix unit tests isolated.
- **Startup runtime (`src/Roda/EgoRuntime.cs`, wired in `src/Roda/Program.cs`):**
  - Refreshes `callers.json` on startup and on `SpokeManager.Instance.Changed`.
  - Resolves `ego-daemon.exe` via `SpokeManager.PlaceOf("ego")` (with fallback to `%LocalAppData%\Roda\Parts\Spoke-Ego\ego-daemon.exe`), starts the daemon if installed, connects Roda's persistent `roda-shell` pipe, wires `EgoApprovalWindow.ShowPrompt` on the UI thread, sets `GarrioSecrets.DefaultStore`, and runs `EgoMigrator.MigrateGarrioAsync` once on first connect.
- **You / Spoke-Ego UI (`src/Roda.ActionCentre/PanelWindow.User.cs`, `EgoApprovalWindow.cs`, `EgoIdentitiesWindow.cs`):**
  - 320 DIP `You · Spoke-Ego` view in the status panel (`3860A–3865A`): All / Personal / Work filter, secrets grouped by program with plain-English policy & one-click Revoke, quiet `Log intact` / `Log changed` badge, `Open full window...`, calm `Not running` card with `Start Spoke-Ego`.
  - **Website passwords companion (Option 1, `src/Roda.Common/Ego/PasswordManagers.cs`, `src/Roda.Programs/recommended-programs.tsv`):**
    - `Bitwarden.Bitwarden` (`bitwarden`, `GPL-3.0`) added right beneath `KeePassXCTeam.KeePassXC` (`keepassxc`, `GPL-2.0-or-later`) in `recommended-programs.tsv`.
    - `You` panel shows a compact **Website passwords** section (KeePassXC first, then Bitwarden): **Open** + **New password** (CSPRNG 20-char password copied via `ClipboardWrite.TrySetText` and auto-cleared after 30s if unchanged) when installed, or **Install KeePassXC** / **Install Bitwarden** (via `ActionCentreHost.InstallRecommendedProgram` → `ProgramOffer.InstallAsync`) when neither is installed.

---

## 2. Verification Done

- `Spoke-Ego` (`Ego.Tests`): **12/12 passed** (Debug & Release via `pack.ps1`), including end-to-end named-pipe tests for caller hash verification, live `grant.revoked`, live `approval.prompt` → `AlwaysAllow` upgrade, and automatic `callers.json` reload.
- `Roda.Settings.Tests` (`EgoIntegrationTests|Spoke`): **53/53 passed**.
- `Roda.Programs.Tests`: **33/33 passed**.
- `Roda.ActionCentre.Tests`: **268/268 passed**.
- Builds: Desktop (`Roda.csproj`) **0 errors**; RodaPE (`Roda.csproj -p:RodaPE=true`) **0 errors**.

---

## 3. Remaining to Finish v1 & Ship

1. **Live Windows smoke test (not yet run):**
   - Install `Spoke-Ego` via Settings → Spokes (verifying GitHub release download + `SHA256SUMS` check).
   - Verify `callers.json` is written on startup and `ego-daemon.exe` accepts `Roda.exe` as `roda-shell`.
   - Open `You` panel: verify running state, Personal/Work filter, `Open full window...`, audit badge, and Website passwords row (Open / New password 30s clear / Install flow).
   - Trigger `AskOnce` (`EgoApprovalWindow`) and `WindowsHello` (`UserConsentVerifier`) live.
   - Verify automatic one-time migration of a test Garrio secret from Windows Credential Manager into Ego.
2. **Connect first live Spoke clients:**
   - Wire `Spoke-Garrio` (`garrio/history-key`, `garrio/account/*`), then `Spoke-Quaero` (`quaero/connection/*`) and `Machines` (`machines/*`).
3. **Pre-release security (`Spoke-Ego/docs/THREAT-MODEL.md` §7):**
   - Add `WinVerifyTrust` publisher checks in `WindowsCallerVerifier` once release code signing lands (`3852A`).
   - Add `SharpFuzz` targets for JSON-RPC framing and vault parsing.
   - Complete an outside security review of `Ego.Core` + `Ego.Daemon`.

---

## 3a. Google sign-in and calendars (24 Dec 2026)

The owner asked for Google account login on 24 Dec 2026 and chose Roda's own Google registration for his account only
first ("A: just me first"); see `docs/ROADMAP.md`, section 3y. This is item 4 of the list below, for Google, built in
`Ego.Daemon` so `Ego.Core` stays network-free.

- **Spoke-Ego 0.2.0** (`src/Ego.Daemon/GoogleAccounts.cs`, `PendingSignIn.cs`; contract in Spoke-Ego's
  `docs/INTERFACE.md`, section 4.5; threats T11 and T12 in `docs/THREAT-MODEL.md`): OAuth 2.0 with PKCE in the
  person's own browser, answer caught on `127.0.0.1` for five minutes at most. Permissions: the address, and reading
  the calendar list and events. The refresh token stays in the vault under `account/google/<number>`; no `secret.*`
  call can read, write or delete `account/*`. Roda gets access tokens that last about an hour (`account.token`).
  Sign-out revokes at Google. New error codes -32009 (sign in again) and -32010 (Google not reached).
- **Roda, the Google section** of the You panel and, the same one, of the full Spoke-Ego window
  (`src/Roda.ActionCentre/GoogleAccountSection.cs`): "Update Spoke-Ego" with an
  older Ego; "Choose Google's file..." for the registration file Google gives for a "Desktop app" (read by
  `EgoUiModel.TryReadGoogleClient`, kept in Ego, never in a repository); "Sign in with Google" opens the browser and
  shows the wheel and the time waited, with Cancel; each signed-in account with Sign out, and "Sign in again" when
  Google no longer takes the login. Another file can be chosen while no account is signed in. Signed-in accounts and
  the registration are not listed as keys to revoke.
- **The clock** (`src/Roda.MenuBarExtensions/OnlineCalendars.cs`): the ticked Google calendars, read only, beside the
  calendar files and iCal addresses, on one 15-minute timer; Ego connecting, a sign-in or a sign-out reads at once.
  A 403 from Google Calendar is shown on the account's line (most often the Calendar API is off in Google's console).
- **Verification (24 Dec 2026):** Spoke-Ego tests 30 of 30 (13:33 to 13:34); Roda's pipe test of the `account.*`
  calls against the mock Ego in `EgoIntegrationTests.cs`. Not run against the real Google; the VM run is recorded in
  the pull request.

---

## 4. Evaluated v2+ Roadmap (Post-v1)

Discussed and prioritized on 20 Dec 2026 (each UI/behaviour change needs decision cards before building):

1. **Time-boxed grants (`expires_utc`) + "Lock Work secrets" / lock-on-Win+L:** Extends `GrantRecord` with optional expiry and pushes `grant.revoked` for Work-profile secrets on demand or workstation lock.
2. **Encrypted backup/export (`3856A`, Argon2id) → TPM master-key sealing (`3851A`):** Backup/recovery first so hardware-bound TPM sealing never permanently strands a user's Garrio history key on motherboard failure.
3. **OpenSSH agent (`\\.\pipe\openssh-ssh-agent`):** Serves `SshTunnel.cs`, Machines, and `git` without keys leaving Ego; identifies calling exe name in prompt/audit and leans on `WindowsHello` / `AskEveryTime` (cannot require Spoke manifest for arbitrary `ssh.exe`/`git.exe`).
4. **OAuth 2.0 PKCE + short-lived tokens (`Ego.OAuth`):** Separate capability module so `Ego.Core` stays network-free; first consumers are §3y Clock calendars (Google / Microsoft 365 / CalDAV) and SoMe. Can launch Helium with Personal/Work browser profiles for sign-in.
5. **Shared audit/approval layer (`3853A`):** Keep non-account approvals (Roda MCP server `1982C`, `Spoke-Struo` jobs `2754B`) out of Ego's vault core; share the JSONL hash-chain format and `EgoApprovalWindow` UX into one Activity view, while Ego stores `code/provider/*` API keys (`3854A`).
6. **CLI / scripts:** Do **not** ship an unrestricted `ego get` CLI with `Silent` grants (collapses per-caller identity `3852A`). Prefer `ego run` (inject-only, no `Silent` grants) or direct `Spoke-Struo` integration.
7. **Website password managers:** Keep website autofill out of `Spoke-Ego` (KeePassXC and Bitwarden handle PSL/iframe security, browser extensions, and phone sync). Option 1 is built; **Option 2** (Roda-skinned Quick Lookup talking to an already-unlocked KeePassXC) is an optional later slice; **Option 3** (custom `.kdbx` editor) is skipped.
