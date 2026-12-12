# The VM round: Roda's own tailscaled beside an official Tailscale

The open question in ROADMAP 3y is whether Roda drives an installed Tailscale or carries `tailscaled` itself as a
Spoke. Reading Tailscale's source (12 Dec 2026) settled some of it and left the rest to a test:

- **Settled by the source.** The daemon's pipe lets ordinary users connect, and every connection it accepts may read
  and write. The first Windows user connected holds the daemon. `wintun.dll` may be shipped unmodified next to
  `tailscaled.exe`. The adapter name, pipe, state folder and port can each be changed with a flag.
- **Open, so tested here.**
  - The service name ("Tailscale") and the adapter's GUID are fixed in the code.
  - Nobody has checked whether the flags reach the child process the service starts.
  - Which local API commands need administrator.
  - Who signed `wintun.dll`.
  - What happens when an official install comes and goes beside Roda's copy, since the Wintun driver is shared.

Script: `dev/vm-shell-test/Test-Tailscaled.ps1` (in the VM), prepared by `Host-RodaVm.ps1 -Action Tailscaled`.
Neither has been run yet: expect to fix small things on the first run.

## What it needs

- The Windows 11 Hyper-V VM of the shell test, signed in once, with Guest Services on (PowerShell Direct).
- A folder on the host with:
  - `tailscaled.exe` and `tailscale.exe` built from an upstream tag, unmodified. With Go on any PC:
    `git clone --branch <tag> https://github.com/tailscale/tailscale`, then, with `GOOS=windows` and `GOARCH=amd64`
    set, `go build -o tailscaled.exe ./cmd/tailscaled` and `go build -o tailscale.exe ./cmd/tailscale`.
  - `wintun.dll` from the zip on wintun.net (`bin\amd64`), as downloaded.
  - The official Tailscale `.msi` for Windows from tailscale.com/download, for the Beside and Remove stages.
- An elevated PowerShell on the host. In the VM: an elevated window and a normal one.

Roda itself is not needed: the test is about the daemon, and the shell is not changed.

## Steps

1. **Prepare** (host): `.\Host-RodaVm.ps1 -Action Tailscaled -VMName <vm> -TailscaledFolder <folder>`.
   It checkpoints the VM ("Before tailscaled test") and copies the script and the folder to `C:\RodaTest`.
2. **In the VM**, one stage at a time: `powershell -ExecutionPolicy Bypass -File C:\RodaTest\Test-Tailscaled.ps1 -Stage <stage>`

   | Stage | Window | What it does |
   | --- | --- | --- |
   | Alone | elevated | Signers of `wintun.dll` and `tailscaled.exe`. Roda's copy as service `RodaTailscale`, adapter `RodaTail`, its own pipe, state folder and port 41642. Whether those flags reach the child process. The local API commands as administrator, the baseline |
   | User | normal | The same commands as an ordinary user, against each pipe that is up: which are refused |
   | Beside | elevated | Installs the official `.msi` quietly while Roda's copy runs. Both services, adapters (with GUIDs), pipes and processes, then each service restarted in turn |
   | User | normal | Again, now against both daemons |
   | Remove | elevated | Uninstalls the official Tailscale. Does Roda's copy keep running, get its adapter back after a restart, keep the Wintun driver |

   The login command points at `https://headscale.invalid`, which cannot exist, so no tailnet is ever joined:
   the answer only tells "refused" apart from "could not reach the server".
3. **Collect** (host): `.\Host-RodaVm.ps1 -Action Collect -VMName <vm>`. Each stage leaves
   `C:\RodaTest\results\tailscaled <date time> <stage>\` with `results.md`, `results.json` and `raw\` (every
   command's full output, the installer logs).
4. **Restore** (host): `.\Host-RodaVm.ps1 -Action Restore -VMName <vm> -CheckpointName 'Before tailscaled test'`.
   `-Stage Clean` in the VM removes Roda's test service and state folder instead, but not the official install.

## What the results decide

| Result | If yes | If no |
| --- | --- | --- |
| A05-A09: Roda's copy runs under its own service name with its own adapter, pipe and state | A Spoke can carry `tailscaled` unmodified | Roda needs a patched build (the service name), or must use the official names and so can never sit beside an official install |
| B03: two adapters share a GUID | The two cannot run at once: the Spoke must adopt an official install, never run beside it | Side by side is possible, though still not wanted |
| R04-R06: Roda's copy survives the official uninstall | Leaving the official install alone is safe | The Spoke must check for Wintun and repair it after another program's uninstall |
| U1x against A2x: commands refused as an ordinary user | Roda's network item asks for administrator for those, or gets them through a helper | Roda drives everything as the user |
| A01: `wintun.dll` signed by WireGuard LLC | The Spoke ships it as is, with no driver signing of its own | Stop: find out what is being shipped |
