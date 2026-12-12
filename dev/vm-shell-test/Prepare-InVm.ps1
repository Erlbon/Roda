<#
.SYNOPSIS
    Runs inside the test VM at the test user's sign-in, once: unpacks Roda and makes it this user's logon shell.

.DESCRIPTION
    Host-RodaVm.ps1 -Action Prepare copies this script, Roda.zip and a one-line starter into the VM with Copy-VMFile
    (Hyper-V's guest services: no password, no network). The starter sits in this user's Startup folder, so this runs at
    the next sign-in. It unpacks Roda to C:\RodaTest\Roda, sets HKCU Winlogon "Shell" (the value Roda.exe /makeshell
    writes), removes the starter and restarts Windows; the automatic sign-in after that starts Roda. A log goes to C:\RodaTest\prepare.log.
#>
$ErrorActionPreference = 'Stop'
$root = 'C:\RodaTest'
$log = Join-Path $root 'prepare.log'
$starter = Join-Path ([Environment]::GetFolderPath('Startup')) 'Roda-test-prepare.cmd'
function Write-Log($text) { Add-Content -Path $log -Value ("{0:HH:mm:ss} {1}" -f (Get-Date), $text) }

try {
    Write-Log "Prepare as $env:USERNAME"
    New-Item -ItemType Directory -Force -Path (Join-Path $root 'results') | Out-Null
    $target = Join-Path $root 'Roda'
    if (Test-Path $target) {
        # A second Prepare finds Roda running from this folder as the shell, and its files cannot be removed. A stopped
        # Roda is started again (by its watchdog or by Windows, seen 12 Dec 2026), so stop and remove until it is gone.
        for ($try = 1; Test-Path $target; $try++) {
            $running = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -like "$target\*" } |
                Sort-Object { $_.CommandLine -notmatch '/watchdog=' })
            foreach ($p in $running) { Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue }
            if ($running) {
                Wait-Process -Id $running.ProcessId -Timeout 30 -ErrorAction SilentlyContinue
                Write-Log "Stopped $($running.Count) running from $target"
            }
            try { Remove-Item -Recurse -Force $target }
            catch { if ($try -ge 20) { throw }; Start-Sleep -Milliseconds 500 }
        }
    }
    Expand-Archive -Path (Join-Path $root 'Roda.zip') -DestinationPath $target -Force
    Remove-Item (Join-Path $root 'Roda.zip') -Force
    Write-Log "Roda unpacked to $target"

    $key = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Winlogon'
    $old = (Get-ItemProperty -Path $key -Name Shell -ErrorAction SilentlyContinue).Shell
    Set-ItemProperty -Path $key -Name Shell -Value (Join-Path $target 'Roda.exe')
    Write-Log "Shell was: $(if ($old) { $old } else { '(not set)' }); now: $(Join-Path $target 'Roda.exe')"

    Remove-Item $starter -Force -ErrorAction SilentlyContinue
    # Restart, not sign out: automatic sign-in happens only when Windows starts, so a sign-out would stop at the lock
    # screen.
    Write-Log 'Done; restarting so the next automatic sign-in starts Roda'
    & shutdown.exe /r /t 0
}
catch {
    Write-Log "FAILED: $($_.Exception.Message)"
    Remove-Item $starter -Force -ErrorAction SilentlyContinue
}
