<#
.SYNOPSIS
    Prepares, collects from and restores the Windows 11 Hyper-V VM for the Roda shell test (docs/vm-shell-test.md).

.DESCRIPTION
    Runs on the host, in an elevated Windows PowerShell or PowerShell 7 with the Hyper-V module.
    Prepare needs no password: it copies with Copy-VMFile and restarts the VM. Collect, Explorer and Tailscaled talk to
    the VM through PowerShell Direct, which needs the test user's password: Windows refuses it for a user without one.

    -Action Prepare   Checkpoint the VM, copy Roda and the in-VM scripts to C:\RodaTest with Copy-VMFile (no password),
                      and restart it. At the test user's sign-in Prepare-InVm.ps1 unpacks Roda, makes it the user's
                      logon shell (HKCU Winlogon "Shell", the value Roda.exe /makeshell writes) and restarts; the
                      automatic sign-in after that starts Roda. Nothing else in the VM changes. -NoRestart leaves the restart to you.
    -Action Collect   Copy C:\RodaTest\results back to the host, into .\results\<VM name>.
    -Action Restore   Revert the VM to the checkpoint Prepare made. Asks first: everything since Prepare is lost.
    -Action Explorer  Make Explorer the test user's shell again without reverting (Roda.exe /explorershell's change).
    -Action Tailscaled
                      For the tailscaled side-by-side test (docs/vm-tailscaled-test.md): checkpoint the VM as
                      "Before tailscaled test", copy Test-Tailscaled.ps1 to C:\RodaTest and the -TailscaledFolder
                      (tailscaled.exe, tailscale.exe, wintun.dll, the official Tailscale .msi) to C:\RodaTest\tailscaled.
                      Roda itself is not copied and the shell is not changed. Restore with
                      -Action Restore -CheckpointName 'Before tailscaled test'.

.EXAMPLE
    .\Host-RodaVm.ps1 -Action Prepare -VMName Win11-Roda -RodaFolder C:\Code\Roda\publish\x64
.EXAMPLE
    .\Host-RodaVm.ps1 -Action Tailscaled -VMName Win11-Roda -TailscaledFolder C:\Temp\tailscaled-test
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Prepare', 'Collect', 'Restore', 'Explorer', 'Tailscaled')][string]$Action,
    [Parameter(Mandatory)][string]$VMName,
    # The folder holding Roda.exe and its files (a publish folder); needed for Prepare only.
    [string]$RodaFolder,
    # The folder with tailscaled.exe, tailscale.exe, wintun.dll and the official .msi; needed for Tailscaled only.
    [string]$TailscaledFolder,
    # The test user in the VM; asked for when not given.
    [pscredential]$Credential,
    [string]$CheckpointName = 'Before Roda shell test',
    # Default: .\results beside this script (set below: Windows PowerShell 5.1 leaves $PSScriptRoot empty in param defaults)
    [string]$ResultsFolder,
    # Prepare: the test user's name in the VM (its Startup folder is used), and whether to leave the VM running as it is
    [string]$TestUser = 'rodatest',
    [switch]$NoRestart
)

$ErrorActionPreference = 'Stop'
if (-not $ResultsFolder) { $ResultsFolder = Join-Path $PSScriptRoot 'results' }
$GuestRoot = 'C:\RodaTest'
$WinlogonKey = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Winlogon'

function Get-TestSession {
    if (-not $script:Credential) { $script:Credential = Get-Credential -Message "The test user in VM '$VMName'" }
    New-PSSession -VMName $VMName -Credential $script:Credential
}

$vm = Get-VM -Name $VMName
if ($vm.State -ne 'Running' -and $Action -ne 'Restore') { throw "VM '$VMName' is $($vm.State); start it and sign in once first." }

switch ($Action) {
    'Prepare' {
        if (-not $RodaFolder -or -not (Test-Path (Join-Path $RodaFolder 'Roda.exe'))) {
            throw "-RodaFolder must be a folder with Roda.exe in it."
        }
        # A second Prepare keeps the first checkpoint: two of one name break Restore
        if (Get-VMSnapshot -VM $vm -Name $CheckpointName -ErrorAction SilentlyContinue) {
            Write-Host "Checkpoint '$CheckpointName' of $VMName is there already; kept."
        } else {
            Write-Host "Checkpoint '$CheckpointName' of $VMName ..."
            Checkpoint-VM -VM $vm -SnapshotName $CheckpointName
        }

        # No password (MSJW, 12 Dec 2026): Copy-VMFile goes through Hyper-V's guest services. Prepare-InVm.ps1 runs at the
        # test user's next sign-in (a starter in their Startup folder), unpacks Roda and sets their Shell value.
        Enable-VMIntegrationService -VM $vm -Name 'Guest Service Interface'
        $zip = Join-Path ([IO.Path]::GetTempPath()) "Roda-$VMName.zip"
        Write-Host "Packing $RodaFolder ..."
        if (Test-Path $zip) { Remove-Item $zip -Force }
        Compress-Archive -Path (Join-Path $RodaFolder '*') -DestinationPath $zip -CompressionLevel Fastest
        $starter = Join-Path ([IO.Path]::GetTempPath()) 'Roda-test-prepare.cmd'
        Set-Content -Path $starter -Encoding Ascii -Value "@powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File $GuestRoot\Prepare-InVm.ps1"
        $startup = "C:\Users\$TestUser\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup\Roda-test-prepare.cmd"
        $copies = @(
            @{ From = $zip; To = "$GuestRoot\Roda.zip" },
            @{ From = (Join-Path $PSScriptRoot 'Prepare-InVm.ps1'); To = "$GuestRoot\Prepare-InVm.ps1" },
            @{ From = (Join-Path $PSScriptRoot 'Test-RodaShell.ps1'); To = "$GuestRoot\Test-RodaShell.ps1" },
            @{ From = $starter; To = $startup })
        foreach ($c in $copies) {
            Write-Host "Copying to $($c.To) ..."
            Copy-VMFile -VM $vm -SourcePath $c.From -DestinationPath $c.To -FileSource Host -CreateFullPath -Force
        }
        Remove-Item $zip, $starter -Force

        if ($NoRestart) {
            Write-Host 'Copied. At the test user''s next sign-in Roda is unpacked and made the shell; that sign-in ends by restarting Windows.'
        } else {
            Write-Host "Restarting ${VMName}: the sign-in after it prepares Roda and restarts, the one after that starts Roda."
            # -Type Reboot asks Windows in the VM to restart; the default is a hard reset, which can lose the files just
            # copied before the VM has written them to its disk.
            Restart-VM -VM $vm -Type Reboot -Force
        }
        Write-Host "Log in the VM: $GuestRoot\prepare.log. Then run in a PowerShell window there:"
        Write-Host "  powershell -ExecutionPolicy Bypass -File $GuestRoot\Test-RodaShell.ps1"
        Write-Host '(Win+R works if the Programs menu does not; Ctrl+Shift+Esc > Run new task also works.)'
    }
    'Tailscaled' {
        foreach ($f in 'tailscaled.exe', 'tailscale.exe', 'wintun.dll') {
            if (-not $TailscaledFolder -or -not (Test-Path (Join-Path $TailscaledFolder $f))) {
                throw "-TailscaledFolder must hold $f (see docs/vm-tailscaled-test.md)."
            }
        }
        if (-not (Get-ChildItem $TailscaledFolder -Filter '*.msi')) {
            Write-Warning "No official Tailscale .msi in -TailscaledFolder: stages Alone and User work, Beside and Remove need it."
        }
        $cpName = 'Before tailscaled test'
        Write-Host "Checkpoint '$cpName' of $VMName ..."
        Checkpoint-VM -VM $vm -SnapshotName $cpName

        $s = Get-TestSession
        try {
            Invoke-Command -Session $s -ScriptBlock {
                param($root) New-Item -ItemType Directory -Force -Path "$root\tailscaled", "$root\results" | Out-Null
            } -ArgumentList $GuestRoot
            Copy-Item -ToSession $s -Path (Join-Path $TailscaledFolder '*') -Destination "$GuestRoot\tailscaled" -Recurse -Force
            Copy-Item -ToSession $s -Path (Join-Path $PSScriptRoot 'Test-Tailscaled.ps1') -Destination $GuestRoot -Force
        }
        finally { Remove-PSSession $s }

        Write-Host ''
        Write-Host 'Next, in the VM, one stage at a time (elevated window unless said otherwise):'
        Write-Host "  powershell -ExecutionPolicy Bypass -File $GuestRoot\Test-Tailscaled.ps1 -Stage Alone"
        Write-Host "  ... -Stage User      (in a NORMAL, not elevated, window)"
        Write-Host "  ... -Stage Beside"
        Write-Host "  ... -Stage User      (normal window again)"
        Write-Host "  ... -Stage Remove"
        Write-Host "Then: -Action Collect, and -Action Restore -CheckpointName '$cpName'."
    }
    'Collect' {
        $s = Get-TestSession
        try {
            $dest = Join-Path $ResultsFolder $VMName
            New-Item -ItemType Directory -Force -Path $dest | Out-Null
            Copy-Item -FromSession $s -Path "$GuestRoot\results\*" -Destination $dest -Recurse -Force
            Write-Host "Results copied to $dest"
        }
        finally { Remove-PSSession $s }
    }
    'Explorer' {
        $s = Get-TestSession
        try {
            Invoke-Command -Session $s -ScriptBlock {
                param($key) Remove-ItemProperty -Path $key -Name Shell -ErrorAction SilentlyContinue
            } -ArgumentList $WinlogonKey
            Write-Host 'Explorer is the test user''s shell again from the next sign-in.'
        }
        finally { Remove-PSSession $s }
    }
    'Restore' {
        $cp = Get-VMSnapshot -VM $vm -Name $CheckpointName -ErrorAction SilentlyContinue | Sort-Object CreationTime | Select-Object -Last 1
        if (-not $cp) { throw "No checkpoint '$CheckpointName' on $VMName." }
        Write-Warning "Reverting $VMName to '$($cp.Name)' of $($cp.CreationTime). Everything in the VM since then is lost; collect the results first."
        Restore-VMSnapshot -VMSnapshot $cp   # asks for confirmation
    }
}
